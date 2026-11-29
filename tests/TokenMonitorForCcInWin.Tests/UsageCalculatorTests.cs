using TokenMonitorForCcInWin.Core.Calculation;
using TokenMonitorForCcInWin.Core.Models;
using Xunit;

namespace TokenMonitorForCcInWin.Tests;

/// <summary>
/// Tests for budget pace, linear regression and burn metrics.
/// Port of tests/test_calculator.py.
/// </summary>
public class UsageCalculatorTests
{
    [Fact]
    public void CalculateBudgetPace_HalfwayThroughWindow_ReturnsHalf()
    {
        var now = new DateTimeOffset(2026, 10, 10, 12, 0, 0, TimeSpan.Zero);
        // Reset in 2.5 hours within a 5-hour window -> 50 % pace
        DateTimeOffset resetsAt = now.AddHours(2.5);

        double pace = UsageCalculator.CalculateBudgetPace(resetsAt, windowHours: 5.0, now: now);

        Assert.Equal(0.5, pace, precision: 2);
    }

    [Fact]
    public void CalculateBurnRateLinearRegression_ThreePoints_ReturnsSlope()
    {
        // 3 points: 0h=10%, 1h=20%, 2h=30% -> 10 %/h
        var points = new List<(double Hours, double Pct)> { (0.0, 10.0), (1.0, 20.0), (2.0, 30.0) };

        double slope = UsageCalculator.CalculateBurnRateLinearRegression(
            points, windowHours: 5.0, minPoints: 3, minSpanPct: 0.1);

        Assert.Equal(10.0, slope, precision: 2);
    }

    [Fact]
    public void CalculateRecentBurnRate_SteepRecentPhase_IgnoresFlatEarlyPhase()
    {
        const double now = 1_000_000.0;
        const double h = 3600.0;
        // windowHours 5 -> sliding window = 0.75h (45 min)
        var points = new List<(double Hours, double Pct, double Ts)>
        {
            // Flat early phase, outside the last 45 min
            (0.0, 40.0, now - 4 * h),
            (1.0, 42.0, now - 3 * h),
            (2.0, 44.0, now - 2 * h),
            // Steep recent phase within the last 45 min: 60 -> 70 -> 80 over 0.5h = 40 %/h
            (3.5, 60.0, now - 1800.0),
            (3.75, 70.0, now - 900.0),
            (4.0, 80.0, now),
        };

        double rate = UsageCalculator.CalculateRecentBurnRate(points, now, windowHours: 5.0);

        // Current pace (~40 %/h), not the full-window average (~10 %/h)
        Assert.Equal(40.0, rate, precision: 1);
    }

    [Fact]
    public void CalculateRecentBurnRate_TooFewRecentPoints_FallsBackToLastMinPoints()
    {
        const double now = 1_000_000.0;
        const double h = 3600.0;
        var points = new List<(double Hours, double Pct, double Ts)>
        {
            // Skewed early phase: would pull down the full-window average (~1 %/h)
            (0.0, 0.0, now - 10 * h),
            (1.0, 100.0, now - 9 * h),
            // The last 3 points rise cleanly at 10 %/h
            (2.0, 20.0, now - 3 * h),
            (3.0, 30.0, now - 2 * h),
            // Only one point in the last 45 min -> fall back to the last min_points (3)
            (4.0, 40.0, now),
        };

        double rate = UsageCalculator.CalculateRecentBurnRate(points, now, windowHours: 5.0);
        double fullWindow = UsageCalculator.CalculateBurnRateLinearRegression(
            points.Select(p => (p.Hours, p.Pct)).ToList(), windowHours: 5.0);

        // The fallback uses the last 3 points (10 %/h), not the diluted full window
        Assert.Equal(10.0, rate, precision: 1);
        Assert.NotEqual(fullWindow, rate, precision: 1);
    }

    [Fact]
    public void CalculateBurnMetrics_RecentAcceleration_ProjectsExhaustionBeforeReset()
    {
        var now = new DateTimeOffset(2026, 10, 10, 10, 0, 0, TimeSpan.Zero);
        DateTimeOffset resetsAt = now.AddHours(1); // Reset in 60 min

        // Long flat phase, then a steep acceleration in the last ~30 min
        var records = new List<SnapshotRecord>
        {
            CreateSessionRecord(now.AddHours(-3), 0.40, resetsAt),
            CreateSessionRecord(now.AddHours(-2), 0.44, resetsAt),
            CreateSessionRecord(now.AddHours(-1), 0.50, resetsAt),
            CreateSessionRecord(now.AddMinutes(-30), 0.62, resetsAt),
            CreateSessionRecord(now.AddMinutes(-15), 0.70, resetsAt),
            CreateSessionRecord(now, 0.78, resetsAt),
        };

        BurnMetrics metrics = UsageCalculator.CalculateBurnMetrics(
            records, LimitType.Session, resetsAt, windowHours: 5.0, currentUtilization: 0.78, now: now);

        // Current pace ~32 %/h -> 100 % in well under 60 min -> alarm before reset
        Assert.True(metrics.BurnRatePctPerHour > 25.0,
            $"Burn-Rate sollte das aktuelle Tempo abbilden, war {metrics.BurnRatePctPerHour}");
        Assert.True(metrics.Hits100BeforeReset);
    }

    [Fact]
    public void CalculateBurnMetrics_SteadyBurn_ProjectsExhaustionBeforeReset()
    {
        var now = new DateTimeOffset(2026, 10, 10, 10, 0, 0, TimeSpan.Zero);
        DateTimeOffset resetsAt = now.AddHours(3); // Reset in 180 min

        var records = new List<SnapshotRecord>
        {
            CreateSessionRecord(now.AddHours(-2), 0.2, resetsAt),
            CreateSessionRecord(now.AddHours(-1), 0.4, resetsAt),
            CreateSessionRecord(now, 0.6, resetsAt),
        };

        // Slope = 20 %/h. Remaining = 40 %. Time to 100 % = 2h = 120 min.
        // Reset in 180 min -> hits_100_before_reset must be true.
        BurnMetrics metrics = UsageCalculator.CalculateBurnMetrics(
            records, LimitType.Session, resetsAt, windowHours: 5.0, currentUtilization: 0.6, now: now);

        Assert.Equal(60.0, metrics.Utilization);
        Assert.Equal(20.0, metrics.BurnRatePctPerHour, precision: 1);
        Assert.Equal(120, metrics.EstimatedMinutesTo100);
        Assert.True(metrics.Hits100BeforeReset);
    }

    [Fact]
    public void CalculateBurnMetrics_InactiveSession_ZeroBurnAndIdle()
    {
        var now = new DateTimeOffset(2026, 10, 10, 10, 0, 0, TimeSpan.Zero);
        DateTimeOffset resetsAt = now.AddHours(3);

        var records = new List<SnapshotRecord>
        {
            CreateSessionRecord(now.AddHours(-1), 0.4, resetsAt),
            CreateSessionRecord(now, 0.6, resetsAt),
        };

        BurnMetrics metrics = UsageCalculator.CalculateBurnMetrics(
            records, LimitType.Session, resetsAt, windowHours: 5.0,
            currentUtilization: 0.6, now: now, isActive: false);

        Assert.Equal(0.0, metrics.BurnRatePctPerHour);
        Assert.Equal(TrendLevel.Idle, metrics.Trend);
        Assert.Null(metrics.EstimatedMinutesTo100);
        Assert.False(metrics.Hits100BeforeReset);
        Assert.False(metrics.IsActive);
    }

    [Fact]
    public void CalculateBurnMetrics_ResetDropInWindow_IgnoresOldSession()
    {
        var now = new DateTimeOffset(2026, 10, 10, 14, 0, 0, TimeSpan.Zero);
        DateTimeOffset resetsAt = now.AddHours(1);

        var records = new List<SnapshotRecord>
        {
            CreateSessionRecord(now.AddHours(-4), 1.0, resetsAt),              // 100 % before the reset
            CreateSessionRecord(now.AddHours(-3).AddMinutes(-55), 0.02, resetsAt), // 2 % right after the reset
            CreateSessionRecord(now.AddHours(-1), 0.10, resetsAt),             // 10 %
            CreateSessionRecord(now, 0.20, resetsAt),                          // 20 %
        };

        BurnMetrics metrics = UsageCalculator.CalculateBurnMetrics(
            records, LimitType.Session, resetsAt, windowHours: 5.0,
            currentUtilization: 0.20, now: now, isActive: true);

        // Despite the initial 100 % value, the burn rate must be positive
        Assert.True(metrics.BurnRatePctPerHour > 0.0);
        Assert.NotEqual(TrendLevel.Idle, metrics.Trend);
        // The chart's start point must no longer show 100 %
        Assert.True(metrics.Chart.Usage[0].Y < 50.0);
    }

    [Fact]
    public void CalculateBurnMetrics_WellIntoWindowAboveSoll_IsAheadOfPace()
    {
        var now = new DateTimeOffset(2026, 10, 10, 12, 0, 0, TimeSpan.Zero);
        // Half the window has passed (pace ~0.5), usage of 78 % is clearly above that
        DateTimeOffset resetsAt = now.AddHours(2.5);

        var records = new List<SnapshotRecord>
        {
            CreateSessionRecord(now.AddHours(-2), 0.4, resetsAt),
            CreateSessionRecord(now, 0.78, resetsAt),
        };

        BurnMetrics metrics = UsageCalculator.CalculateBurnMetrics(
            records, LimitType.Session, resetsAt, windowHours: 5.0,
            currentUtilization: 0.78, now: now, isActive: true);

        Assert.Equal(PaceStatus.AheadOfPace, metrics.PaceStatus);
    }

    [Fact]
    public void CalculateBurnMetrics_ShortlyAfterReset_LowUsage_NotAheadOfPace()
    {
        var now = new DateTimeOffset(2026, 10, 10, 12, 0, 0, TimeSpan.Zero);
        // Only 6 min of 5h have passed (pace ~0.02). 10 % usage would be above the linear
        // target, but must not trigger an "over budget" warning shortly after the reset
        DateTimeOffset resetsAt = now.AddHours(4.9);

        var records = new List<SnapshotRecord>
        {
            CreateSessionRecord(now, 0.10, resetsAt),
        };

        BurnMetrics metrics = UsageCalculator.CalculateBurnMetrics(
            records, LimitType.Session, resetsAt, windowHours: 5.0,
            currentUtilization: 0.10, now: now, isActive: true);

        Assert.NotEqual(PaceStatus.AheadOfPace, metrics.PaceStatus);
    }

    [Fact]
    public void CalculateBurnMetrics_ShortlyAfterReset_HighUsage_NotAheadOfPace()
    {
        var now = new DateTimeOffset(2026, 10, 10, 12, 0, 0, TimeSpan.Zero);
        // Window only ~2 % through: even 50 % usage does not trigger a warning yet,
        // because the minimum time progress (10 %) has not been reached
        DateTimeOffset resetsAt = now.AddHours(4.9);

        var records = new List<SnapshotRecord>
        {
            CreateSessionRecord(now, 0.50, resetsAt),
        };

        BurnMetrics metrics = UsageCalculator.CalculateBurnMetrics(
            records, LimitType.Session, resetsAt, windowHours: 5.0,
            currentUtilization: 0.50, now: now, isActive: true);

        Assert.NotEqual(PaceStatus.AheadOfPace, metrics.PaceStatus);
    }

    [Fact]
    public void CalculateLookbackChart_SevenHours_AnchorsAtCurrentUtilization()
    {
        var now = new DateTimeOffset(2026, 10, 10, 12, 0, 0, TimeSpan.Zero);
        DateTimeOffset resetsAt = now.AddDays(5);

        var records = new List<SnapshotRecord>
        {
            CreateWeeklyRecord(now.AddHours(-8), 0.15, resetsAt),
            CreateWeeklyRecord(now.AddHours(-3), 0.20, resetsAt),
        };

        ChartSeries chart7h = UsageCalculator.CalculateLookbackChart(records, LimitType.Weekly, now, 7.0, 25.0);

        Assert.Equal("-7h", chart7h.LabelStart);
        Assert.Equal("Now", chart7h.LabelEnd);
        Assert.Equal(1.0, chart7h.ElapsedRatio);
        Assert.True(chart7h.Usage.Count >= 2);
        // The chart end must be anchored at the current utilization of 25.0
        Assert.Equal(25.0, chart7h.Usage[^1].Y);
    }

    [Fact]
    public void CalculateBurnMetrics_WeeklyJitter_KeepsFullUsageLine()
    {
        var now = new DateTimeOffset(2026, 10, 10, 12, 0, 0, TimeSpan.Zero);
        DateTimeOffset resetsAt = now.AddDays(5); // 7-day window, reset in 5 days

        // Jittering weekly utilization (± a few %): several drops >= 3 %, but none >= 10 %.
        // With the correct reset threshold (10), NONE of them may count as a reset,
        // otherwise the usage line gets trimmed down to a few points.
        double[] jitter = { 0.18, 0.22, 0.19, 0.23, 0.20, 0.24, 0.21, 0.25, 0.22, 0.25 };
        var records = new List<SnapshotRecord>();
        for (int i = 0; i < jitter.Length; i++)
        {
            // One point per hour -> each one lands in its own 30-min bucket
            records.Add(CreateWeeklyRecord(now.AddHours(i - (jitter.Length - 1)), jitter[i], resetsAt));
        }

        BurnMetrics metrics = UsageCalculator.CalculateBurnMetrics(
            records, LimitType.Weekly, resetsAt, windowHours: 168.0, currentUtilization: 0.25, now: now);

        // All points must be kept (with the wrong threshold of 3, only a few would remain)
        Assert.True(metrics.Chart.Usage.Count >= jitter.Length,
            $"Jitter darf die Verbrauchslinie nicht trimmen, war {metrics.Chart.Usage.Count} Punkte");
    }

    [Fact]
    public void CalculateBurnMetrics_Weekly_ExposesAllChartTimeframes()
    {
        var now = new DateTimeOffset(2026, 10, 10, 12, 0, 0, TimeSpan.Zero);
        DateTimeOffset resetsAt = now.AddDays(5);

        var records = new List<SnapshotRecord>
        {
            CreateWeeklyRecord(now.AddHours(-8), 0.15, resetsAt),
            CreateWeeklyRecord(now.AddHours(-3), 0.20, resetsAt),
        };

        BurnMetrics metrics = UsageCalculator.CalculateBurnMetrics(
            records, LimitType.Weekly, resetsAt, windowHours: 168.0, currentUtilization: 0.25, now: now);

        Assert.NotNull(metrics.Charts);
        Assert.Contains("7h", metrics.Charts);
        Assert.Contains("24h", metrics.Charts);
        Assert.Contains("7d", metrics.Charts);
        Assert.Contains("1M", metrics.Charts);
    }

    [Fact]
    public void CalculateLookbackChart_Month_UsesOlderRecordsAndMonthLabel()
    {
        var now = new DateTimeOffset(2026, 10, 10, 12, 0, 0, TimeSpan.Zero);
        DateTimeOffset resetsAt = now.AddDays(5);

        // A point 20 days back is inside the 1M window (720h), but outside 7d
        var records = new List<SnapshotRecord>
        {
            CreateWeeklyRecord(now.AddDays(-20), 0.10, resetsAt),
            CreateWeeklyRecord(now.AddHours(-3), 0.20, resetsAt),
        };

        ChartSeries month = UsageCalculator.CalculateLookbackChart(
            records, LimitType.Weekly, now, lookbackHours: 720.0, currentUtilPct: 25.0, label: "1M");

        Assert.Equal("-1M", month.LabelStart);
        // The 20-day point must show up as a bucket in the window (more than just the Now anchor)
        Assert.True(month.Usage.Count >= 2);
    }

    /// <summary>
    /// Creates a session snapshot with a constant weekly limit in the background.
    /// </summary>
    private static SnapshotRecord CreateSessionRecord(DateTimeOffset timestamp, double fiveHourUtil, DateTimeOffset resetsAt) =>
        new()
        {
            Timestamp = timestamp,
            FiveHourUtilization = fiveHourUtil,
            FiveHourResetsAt = resetsAt,
            SevenDayAllUtilization = 0.1,
            SevenDayAllResetsAt = timestamp.AddDays(5),
        };

    /// <summary>
    /// Creates a snapshot with only the weekly limit set.
    /// </summary>
    private static SnapshotRecord CreateWeeklyRecord(DateTimeOffset timestamp, double sevenDayUtil, DateTimeOffset resetsAt) =>
        new()
        {
            Timestamp = timestamp,
            SevenDayAllUtilization = sevenDayUtil,
            SevenDayAllResetsAt = resetsAt,
        };
}
