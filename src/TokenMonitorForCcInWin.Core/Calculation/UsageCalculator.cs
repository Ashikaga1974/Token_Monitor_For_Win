using TokenMonitorForCcInWin.Core.Models;

namespace TokenMonitorForCcInWin.Core.Calculation;

/// <summary>
/// Math for budget pace, burn rate and projections.
/// Port of backend/calculator.py. Difference from the original: the burn rate is preferably
/// computed from a sliding recent time window, so projection, ETA and alarm react to the
/// current pace instead of averaging over the whole window (see CalculateRecentBurnRate).
/// </summary>
public static class UsageCalculator
{
    // Fraction of the window length that the burn rate is preferably computed from
    // (5h session -> 45 min, 7-day week -> ~25 h). Keeps the projection responsive without noise.
    private const double RecentBurnWindowFraction = 0.15;

    // The "over budget" warning (AheadOfPace) is only reported if usage is significant in absolute
    // terms AND the window has progressed far enough. Right after a reset the linear target pace
    // is close to 0, so even small usage would otherwise wrongly count as above target.
    private const double AheadOfPaceMinUtilizationPct = 15.0;
    private const double AheadOfPaceMinPace = 0.10;

    // Drop in utilization (in percentage points) at which a real window reset is assumed.
    // Deliberately high (10, not ~3): the API utilization jitters by a few % either way. With a lower
    // threshold the jitter would trim the 7-day weekly chart down to a few points and make the usage
    // line disappear. Real resets zero the counter (a double-digit drop). Must match
    // reset_drop_threshold in backend/calculator.py.
    private const double ResetDropThreshold = 10.0;

    // Fallback point count for the burn rate: if the recent time window is not enough for a regression,
    // the last N points are used instead of averaging over the whole window (matches
    // min_points in backend/calculator.py).
    private const int BurnRateMinPoints = 3;

    /// <summary>
    /// Calculates the linear time progress of a billing window (0.0 to 1.0).
    /// </summary>
    public static double CalculateBudgetPace(DateTimeOffset resetsAt, double windowHours, DateTimeOffset now)
    {
        double totalSeconds = windowHours * 3600.0;
        if (totalSeconds <= 0)
        {
            return 0.0;
        }

        // Share of elapsed time in the whole window
        double remainingSeconds = (resetsAt - now).TotalSeconds;
        double elapsedSeconds = totalSeconds - remainingSeconds;
        double pace = elapsedSeconds / totalSeconds;

        return Math.Clamp(pace, 0.0, 1.0);
    }

    /// <summary>
    /// Calculates the burn rate (percentage points per hour) using linear regression.
    /// With too few points or too short a time span it falls back to the secant slope.
    /// </summary>
    public static double CalculateBurnRateLinearRegression(
        IReadOnlyList<(double Hours, double Pct)> points,
        double windowHours,
        int minPoints = 3,
        double minSpanPct = 0.10)
    {
        if (points.Count < 2)
        {
            return 0.0;
        }

        double hoursSpan = points[^1].Hours - points[0].Hours;
        double minSpanHours = Math.Min(windowHours * minSpanPct, 6.0);

        // Check minimum number of points and time span
        if (points.Count < minPoints || hoursSpan < minSpanHours)
        {
            if (points.Count >= 2 && hoursSpan >= 0.05)
            {
                // Secant slope for a shorter active time window (> 3 minutes)
                double deltaY = points[^1].Pct - points[0].Pct;
                return Math.Max(0.0, deltaY / hoursSpan);
            }

            return 0.0;
        }

        double meanX = points.Average(p => p.Hours);
        double meanY = points.Average(p => p.Pct);

        double numerator = 0.0;
        double denominator = 0.0;
        foreach ((double hours, double pct) in points)
        {
            double dx = hours - meanX;
            numerator += dx * (pct - meanY);
            denominator += dx * dx;
        }

        // Zero variance (all X equal) matches the StatisticsError in the original
        if (denominator == 0.0)
        {
            return 0.0;
        }

        double slope = numerator / denominator;
        return Math.Max(0.0, slope);
    }

    /// <summary>
    /// Calculates the burn rate preferably from a sliding recent time window (the
    /// RecentBurnWindowFraction share of the window length). This way the projection follows the
    /// current pace instead of averaging it over the whole window (a long flat start phase would
    /// otherwise lower the rate artificially). If the recent window has fewer than two points, it
    /// falls back to all points so the rate stays robust when data has gaps.
    /// </summary>
    public static double CalculateRecentBurnRate(
        IReadOnlyList<(double Hours, double Pct, double Ts)> points,
        double nowUnixSeconds,
        double windowHours)
    {
        double cutoff = nowUnixSeconds - (windowHours * 3600.0 * RecentBurnWindowFraction);
        List<(double Hours, double Pct)> recent = points
            .Where(p => p.Ts >= cutoff)
            .Select(p => (p.Hours, p.Pct))
            .ToList();

        if (recent.Count >= 2)
        {
            return CalculateBurnRateLinearRegression(recent, windowHours);
        }

        // Fallback when there are too few recent points: keep only the last BurnRateMinPoints instead
        // of averaging over the whole window. A long flat start phase would otherwise dilute the
        // current rate artificially. (Matches the min_points fallback in backend/calculator.py.)
        List<(double Hours, double Pct)> fallback = points
            .Select(p => (p.Hours, p.Pct))
            .TakeLast(BurnRateMinPoints)
            .ToList();
        return CalculateBurnRateLinearRegression(fallback, windowHours);
    }

    /// <summary>
    /// Calculates a lookback chart series over the last X hours up to now.
    /// </summary>
    public static ChartSeries CalculateLookbackChart(
        IReadOnlyList<SnapshotRecord> records,
        LimitType limitType,
        DateTimeOffset currentTime,
        double lookbackHours,
        double currentUtilPct,
        string? label = null)
    {
        double winStart = UnixSeconds(currentTime) - (lookbackHours * 3600.0);
        // Scale the bucket width so long windows (month) do not break up into thousands of buckets
        double bucketSec = lookbackHours switch
        {
            <= 7.0 => 600.0,    // 10 min
            <= 24.0 => 1800.0,  // 30 min
            _ => 21600.0,       // 6 h (month)
        };

        var buckets = new Dictionary<long, List<(double Ts, double Pct)>>();
        double? prevVal = null;

        foreach (SnapshotRecord record in records)
        {
            double? val = ValueFor(record, limitType);
            if (val is null)
            {
                continue;
            }

            double pct = val.Value <= 1.0 ? val.Value * 100.0 : val.Value;
            if (pct <= 0.0 && currentUtilPct > 5.0)
            {
                continue;
            }

            double ts = UnixSeconds(record.Timestamp);
            if (ts < winStart)
            {
                prevVal = pct;
                continue;
            }

            long bucketIndex = (long)Math.Floor((ts - winStart) / bucketSec);
            AddToBucket(buckets, bucketIndex, (ts, pct));
        }

        var series = new List<ChartPoint>();

        // Set the known previous value at x=0.0 as an anchor
        if (prevVal is not null)
        {
            series.Add(new ChartPoint(0.0, Math.Round(prevVal.Value, 1)));
        }

        foreach (long bucketIndex in buckets.Keys.OrderBy(k => k))
        {
            List<(double Ts, double Pct)> items = buckets[bucketIndex];
            double medianY = Math.Round(Median(items.Select(it => it.Pct).ToList()), 1);
            double latestTs = items[^1].Ts;
            double normX = (latestTs - winStart) / (lookbackHours * 3600.0);
            series.Add(new ChartPoint(Math.Clamp(Math.Round(normX, 4), 0.0, 1.0), medianY));
        }

        // Anchor at x=1.0 with the current utilization
        if (series.Count == 0)
        {
            series.Add(new ChartPoint(0.0, Math.Round(currentUtilPct, 1)));
            series.Add(new ChartPoint(1.0, Math.Round(currentUtilPct, 1)));
        }
        else if (series[^1].X < 1.0)
        {
            series.Add(new ChartPoint(1.0, Math.Round(currentUtilPct, 1)));
        }
        else
        {
            series[^1] = series[^1] with { Y = Math.Round(currentUtilPct, 1) };
        }

        string tag = label ?? $"{(int)lookbackHours}h";
        return new ChartSeries
        {
            ElapsedRatio = 1.0,
            Usage = series,
            Projection = Array.Empty<ChartPoint>(),
            LabelStart = $"-{tag}",
            LabelEnd = "Now",
        };
    }

    /// <summary>
    /// Calculates utilization, projection and visualization data for a limit.
    /// </summary>
    public static BurnMetrics CalculateBurnMetrics(
        IReadOnlyList<SnapshotRecord> records,
        LimitType limitType,
        DateTimeOffset resetsAt,
        double windowHours,
        double currentUtilization,
        DateTimeOffset now,
        bool isActive = true)
    {
        double windowStart = UnixSeconds(resetsAt) - (windowHours * 3600.0);
        double utilPct = currentUtilization <= 1.0 ? currentUtilization * 100.0 : currentUtilization;

        // Bucket size: 5 min (300s) for the 5-hour session, 30 min (1800s) for the weekly limit
        double bucketSec = windowHours <= 5.0 ? 300.0 : 1800.0;

        var rawPoints = new List<(double Ts, double Pct)>();
        foreach (SnapshotRecord record in records)
        {
            if (UnixSeconds(record.Timestamp) < windowStart)
            {
                continue;
            }

            double? val = ValueFor(record, limitType);
            if (val is null)
            {
                continue;
            }

            double pct = val.Value <= 1.0 ? val.Value * 100.0 : val.Value;
            // Ignore corrupted 0% dropouts once usage is already established
            if (pct <= 0.0 && utilPct > 5.0)
            {
                continue;
            }

            rawPoints.Add((UnixSeconds(record.Timestamp), pct));
        }

        rawPoints.Sort((a, b) => a.Ts.CompareTo(b.Ts));

        // Reset detection: a drop of >= ResetDropThreshold, or points above the current utilization,
        // belong to the old session
        int resetIdx = 0;
        for (int i = 0; i < rawPoints.Count - 1; i++)
        {
            double prevPct = rawPoints[i].Pct;
            double nextPct = rawPoints[i + 1].Pct;
            if ((prevPct - nextPct >= ResetDropThreshold) || (prevPct > utilPct + 2.0))
            {
                resetIdx = i + 1;
            }
        }

        while (resetIdx < rawPoints.Count && rawPoints[resetIdx].Pct > utilPct + 2.0)
        {
            resetIdx++;
        }

        List<(double Ts, double Pct)> validPoints = rawPoints.Skip(resetIdx).ToList();

        var buckets = new Dictionary<long, List<(double Ts, double Pct)>>();
        foreach ((double ts, double pct) in validPoints)
        {
            long bucketIndex = (long)Math.Floor((ts - windowStart) / bucketSec);
            AddToBucket(buckets, bucketIndex, (ts, pct));
        }

        // Build smoothed usage points and the regression input
        var points = new List<(double Hours, double Pct, double Ts)>();
        var usageSeries = new List<ChartPoint>();
        double? firstTs = null;

        foreach (long bucketIndex in buckets.Keys.OrderBy(k => k))
        {
            List<(double Ts, double Pct)> items = buckets[bucketIndex];
            double medianY = Math.Round(Median(items.Select(it => it.Pct).ToList()), 1);
            double latestTs = items[^1].Ts;

            firstTs ??= latestTs;

            double elapsedH = (latestTs - firstTs.Value) / 3600.0;
            points.Add((elapsedH, medianY, latestTs));

            double normX = (latestTs - windowStart) / (windowHours * 3600.0);
            usageSeries.Add(new ChartPoint(Math.Clamp(Math.Round(normX, 4), 0.0, 1.0), medianY));
        }

        // Normalized coordinates (0.0 to 1.0) for the chart display
        double elapsedHours = (UnixSeconds(now) - windowStart) / 3600.0;
        double nowNormX = Math.Clamp(Math.Round(elapsedHours / windowHours, 4), 0.0, 1.0);

        if (usageSeries.Count == 0)
        {
            usageSeries.Add(new ChartPoint(nowNormX, Math.Round(utilPct, 1)));
        }
        else if (usageSeries[^1].X < nowNormX)
        {
            usageSeries.Add(new ChartPoint(nowNormX, Math.Round(utilPct, 1)));
        }
        else
        {
            usageSeries[^1] = usageSeries[^1] with { Y = Math.Round(utilPct, 1) };
        }

        double burnPctPerHour = isActive
            ? CalculateRecentBurnRate(points, UnixSeconds(now), windowHours)
            : 0.0;

        double pace = CalculateBudgetPace(resetsAt, windowHours, now);

        // Dynamic trend classification
        TrendLevel trend = !isActive
            ? TrendLevel.Idle
            : burnPctPerHour < 5.0
                ? TrendLevel.Low
                : burnPctPerHour < 15.0
                    ? TrendLevel.Moderate
                    : burnPctPerHour < 30.0
                        ? TrendLevel.High
                        : TrendLevel.Critical;

        double remainingPct = Math.Max(0.0, 100.0 - utilPct);

        // Projected remaining time until 100 % exhaustion
        int? etaMinutes = null;
        if (isActive && burnPctPerHour > 0)
        {
            etaMinutes = (int)((remainingPct / burnPctPerHour) * 60.0);
        }

        int resetsInMinutes = Math.Max(0, (int)((resetsAt - now).TotalSeconds / 60.0));

        // Compare usage against the target pace (with a 5 % buffer). "Over budget" only applies above an
        // absolute minimum usage and minimum time progress, to avoid false alarms shortly after the reset
        // (pace is ~0 then, and any small usage would otherwise be above target).
        double currentRatio = utilPct / 100.0;
        bool aheadOfPace = currentRatio > pace + 0.05
            && utilPct >= AheadOfPaceMinUtilizationPct
            && pace >= AheadOfPaceMinPace;
        PaceStatus paceStatus = aheadOfPace
            ? PaceStatus.AheadOfPace
            : currentRatio < pace - 0.05
                ? PaceStatus.BehindPace
                : PaceStatus.OnPace;

        // Is 100 % reached before the reset?
        bool hits100 = false;
        if (etaMinutes is not null && resetsInMinutes > 0)
        {
            hits100 = etaMinutes.Value < resetsInMinutes;
        }

        // Projection line from now until exhaustion or the end of the window
        double nowNormXProjection = Math.Clamp(elapsedHours / windowHours, 0.0, 1.0);
        var projectionSeries = new List<ChartPoint>
        {
            new(Math.Round(nowNormXProjection, 4), Math.Round(utilPct, 1)),
        };

        if (burnPctPerHour > 0 && utilPct < 100.0)
        {
            double remainingHours = (resetsAt - now).TotalSeconds / 3600.0;
            double hoursTo100 = (100.0 - utilPct) / burnPctPerHour;
            if (hoursTo100 < remainingHours)
            {
                double hitNormX = (elapsedHours + hoursTo100) / windowHours;
                projectionSeries.Add(new ChartPoint(Math.Clamp(Math.Round(hitNormX, 4), 0.0, 1.0), 100.0));
            }
            else
            {
                double projectedY = utilPct + (burnPctPerHour * remainingHours);
                projectionSeries.Add(new ChartPoint(1.0, Math.Round(Math.Min(100.0, projectedY), 1)));
            }
        }
        else
        {
            projectionSeries.Add(new ChartPoint(1.0, Math.Round(utilPct, 1)));
        }

        double elapsedRatio = Math.Round(nowNormXProjection, 4);
        var charts = new Dictionary<string, ChartSeries>
        {
            ["7d"] = new ChartSeries
            {
                ElapsedRatio = elapsedRatio,
                Usage = usageSeries,
                Projection = projectionSeries,
                LabelStart = "Start",
                LabelEnd = "Reset",
            },
            ["24h"] = CalculateLookbackChart(records, limitType, now, 24.0, utilPct),
            ["7h"] = CalculateLookbackChart(records, limitType, now, 7.0, utilPct),
            ["1M"] = CalculateLookbackChart(records, limitType, now, 720.0, utilPct, "1M"),
        };

        var chart = new ChartSeries
        {
            ElapsedRatio = elapsedRatio,
            Usage = usageSeries,
            Projection = projectionSeries,
        };

        return new BurnMetrics
        {
            Utilization = Math.Round(utilPct, 1),
            BudgetPace = Math.Round(pace * 100.0, 1),
            PaceStatus = paceStatus,
            BurnRatePctPerHour = Math.Round(burnPctPerHour, 2),
            Trend = trend,
            IsActive = isActive,
            EstimatedMinutesTo100 = etaMinutes,
            ResetsInMinutes = resetsInMinutes,
            ResetsAt = resetsAt,
            Hits100BeforeReset = hits100,
            Chart = chart,
            Charts = charts,
        };
    }

    /// <summary>
    /// Returns the utilization value of a snapshot for the requested limit type.
    /// </summary>
    private static double? ValueFor(SnapshotRecord record, LimitType limitType) => limitType switch
    {
        LimitType.Session => record.FiveHourUtilization,
        LimitType.Weekly => record.SevenDayAllUtilization,
        LimitType.WeeklySonnet => record.SevenDaySonnetUtilization,
        _ => null,
    };

    /// <summary>
    /// Adds a point to the matching time bucket and creates the bucket if needed.
    /// </summary>
    private static void AddToBucket(
        Dictionary<long, List<(double Ts, double Pct)>> buckets,
        long bucketIndex,
        (double Ts, double Pct) point)
    {
        if (!buckets.TryGetValue(bucketIndex, out List<(double Ts, double Pct)>? list))
        {
            list = new List<(double Ts, double Pct)>();
            buckets[bucketIndex] = list;
        }

        list.Add(point);
    }

    /// <summary>
    /// Median of a list of values. For an even count, the average of the two middle values.
    /// </summary>
    private static double Median(IReadOnlyList<double> values)
    {
        List<double> sorted = values.OrderBy(v => v).ToList();
        int count = sorted.Count;
        int mid = count / 2;
        return count % 2 == 1
            ? sorted[mid]
            : (sorted[mid - 1] + sorted[mid]) / 2.0;
    }

    /// <summary>
    /// Unix time in seconds (with fractional part) for a point in time.
    /// </summary>
    private static double UnixSeconds(DateTimeOffset dt) => (dt - DateTimeOffset.UnixEpoch).TotalSeconds;
}
