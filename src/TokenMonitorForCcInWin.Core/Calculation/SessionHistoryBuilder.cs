using TokenMonitorForCcInWin.Core.Models;

namespace TokenMonitorForCcInWin.Core.Calculation;

/// <summary>
/// Derives past 5-hour sessions from stored usage snapshots. Port of backend/history.py.
/// </summary>
public static class SessionHistoryBuilder
{
    private static readonly TimeSpan SessionWindow = TimeSpan.FromHours(5);

    // The API returns the same reset time with a jitter of some seconds (…:59:59 / …:00:00). Real windows
    // are at least 5h apart, so 1h separates them safely.
    private static readonly TimeSpan SameWindowTolerance = TimeSpan.FromHours(1);

    // Point distance of the usage curve, same as in the 5h chart
    private const double ChartBucketSeconds = 300.0;

    /// <summary>
    /// Groups snapshots into 5-hour sessions, oldest first. Usage from times without snapshots is unknown
    /// and therefore not included.
    /// </summary>
    public static IReadOnlyList<SessionHistoryEntry> Build(IEnumerable<SnapshotRecord> records, DateTimeOffset now)
    {
        List<SnapshotRecord> usable = records
            .Where(r => r.FiveHourUtilization is not null && r.FiveHourResetsAt is not null)
            .OrderBy(r => r.Timestamp)
            .ToList();

        Dictionary<DateTimeOffset, DateTimeOffset> sessionIndex =
            BuildWindowIndex(usable.Select(r => r.FiveHourResetsAt!.Value));
        Dictionary<DateTimeOffset, DateTimeOffset> weeklyIndex =
            BuildWindowIndex(usable.Where(r => r.SevenDayAllResetsAt is not null).Select(r => r.SevenDayAllResetsAt!.Value));

        var sessions = new SortedDictionary<DateTimeOffset, SessionAccumulator>();
        var weeklyPeaks = new Dictionary<DateTimeOffset, double>();
        foreach (SnapshotRecord record in usable)
        {
            DateTimeOffset resetsAt = sessionIndex[record.FiveHourResetsAt!.Value];
            if (!sessions.TryGetValue(resetsAt, out SessionAccumulator? session))
            {
                session = new SessionAccumulator(resetsAt);
                sessions.Add(resetsAt, session);
            }

            session.AddUsage(record.Timestamp, record.FiveHourUtilization!.Value * 100.0);

            if (record.SevenDayAllUtilization is not { } weekly || record.SevenDayAllResetsAt is not { } weeklyReset)
            {
                continue;
            }

            // Maximum over the whole week, so an outdated first value does not inflate the share
            DateTimeOffset week = weeklyIndex[weeklyReset];
            weeklyPeaks[week] = Math.Max(weeklyPeaks.GetValueOrDefault(week), weekly * 100.0);
            session.AddWeekly(week, weeklyPeaks[week]);
        }

        return sessions.Values.Select(s => s.ToEntry(now)).ToList();
    }

    /// <summary>
    /// Maps every jittered reset time to one canonical reset per billing window.
    /// </summary>
    private static Dictionary<DateTimeOffset, DateTimeOffset> BuildWindowIndex(IEnumerable<DateTimeOffset> resets)
    {
        var index = new Dictionary<DateTimeOffset, DateTimeOffset>();
        DateTimeOffset canonical = default;
        DateTimeOffset? previous = null;
        foreach (DateTimeOffset reset in resets.Distinct().Order())
        {
            if (previous is null || reset - previous.Value > SameWindowTolerance)
            {
                canonical = RoundToMinute(reset);
            }

            index[reset] = canonical;
            previous = reset;
        }

        return index;
    }

    private static DateTimeOffset RoundToMinute(DateTimeOffset value)
    {
        long ticks = value.UtcTicks + (TimeSpan.TicksPerMinute / 2);
        return new DateTimeOffset(ticks - (ticks % TimeSpan.TicksPerMinute), TimeSpan.Zero);
    }

    /// <summary>
    /// Collects the snapshots of a single 5-hour window in chronological order.
    /// </summary>
    private sealed class SessionAccumulator(DateTimeOffset resetsAt)
    {
        private readonly DateTimeOffset _startsAt = resetsAt - SessionWindow;
        private readonly SortedDictionary<long, ChartPoint> _points = [];
        private readonly HashSet<DateTimeOffset> _weeklyWindows = [];
        private double _peak;
        private double _weeklyFirst;
        private double _weeklyLast;

        public void AddUsage(DateTimeOffset timestamp, double percent)
        {
            // Running maximum: usage cannot drop within a window, so a lower value is outdated
            _peak = Math.Max(_peak, percent);
            TimeSpan elapsed = timestamp - _startsAt;
            double x = Math.Clamp(elapsed / SessionWindow, 0.0, 1.0);
            long bucket = (long)Math.Floor(elapsed.TotalSeconds / ChartBucketSeconds);
            _points[bucket] = new ChartPoint(Math.Round(x, 4), Math.Round(_peak, 1));
        }

        public void AddWeekly(DateTimeOffset window, double runningPercent)
        {
            if (_weeklyWindows.Count == 0)
            {
                _weeklyFirst = runningPercent;
            }

            _weeklyWindows.Add(window);
            _weeklyLast = runningPercent;
        }

        public SessionHistoryEntry ToEntry(DateTimeOffset now) => new()
        {
            StartsAt = _startsAt,
            ResetsAt = resetsAt,
            IsCurrent = resetsAt > now,
            PeakPercent = Math.Round(_peak, 1),
            // With a weekly reset in the middle of the session the difference is meaningless
            WeeklyDeltaPercent = _weeklyWindows.Count == 1 ? Math.Round(_weeklyLast - _weeklyFirst, 1) : null,
            Usage = [.. _points.Values],
        };
    }
}
