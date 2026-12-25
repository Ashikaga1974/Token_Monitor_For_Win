using TokenMonitorForCcInWin.Core.Models;

namespace TokenMonitorForCcInWin.Core.Calculation;

/// <summary>
/// Places sessions in a local week grid and derives its key figures. Port of HistoryLogic.js.
/// </summary>
public static class HistoryCalendar
{
    /// <summary>
    /// First day of the week that contains <paramref name="date"/>.
    /// </summary>
    public static DateOnly StartOfWeek(DateOnly date, DayOfWeek firstDayOfWeek) =>
        date.AddDays(-(((int)date.DayOfWeek - (int)firstDayOfWeek + 7) % 7));

    /// <summary>
    /// Sessions that start on a local day in [from, to).
    /// </summary>
    public static IReadOnlyList<SessionHistoryEntry> SessionsStartingBetween(
        IEnumerable<SessionHistoryEntry> sessions, DateOnly from, DateOnly to, TimeZoneInfo timeZone) =>
        sessions.Where(s => LocalDay(s.StartsAt, timeZone) is var day && day >= from && day < to).ToList();

    /// <summary>
    /// Average peak usage in percent, or null without sessions.
    /// </summary>
    public static double? AveragePeak(IReadOnlyCollection<SessionHistoryEntry> sessions) =>
        sessions.Count == 0 ? null : sessions.Average(s => s.PeakPercent);

    /// <summary>
    /// Returns the parts of all sessions that fall on the given local day.
    /// </summary>
    public static IReadOnlyList<HistorySegment> SegmentsForDay(
        IEnumerable<SessionHistoryEntry> sessions, DateOnly day, TimeZoneInfo timeZone)
    {
        // Both ends come from the calendar instead of adding 24h, so days with a clock change (23h/25h) stay correct
        DateTimeOffset dayStart = LocalMidnight(day, timeZone);
        DateTimeOffset dayEnd = LocalMidnight(day.AddDays(1), timeZone);

        return sessions
            .Where(s => s.ResetsAt > dayStart && s.StartsAt < dayEnd)
            .Select(s => BuildSegment(s, dayStart, dayEnd, timeZone))
            .ToList();
    }

    /// <summary>
    /// Local calendar day of a point in time.
    /// </summary>
    public static DateOnly LocalDay(DateTimeOffset value, TimeZoneInfo timeZone) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(value, timeZone).DateTime);

    private static HistorySegment BuildSegment(
        SessionHistoryEntry session, DateTimeOffset dayStart, DateTimeOffset dayEnd, TimeZoneInfo timeZone)
    {
        DateTimeOffset from = session.StartsAt < dayStart ? dayStart : session.StartsAt;
        DateTimeOffset to = session.ResetsAt > dayEnd ? dayEnd : session.ResetsAt;

        // Position by wall clock, because the grid has a fixed 24h axis
        double offset = ShareOfDay(from, timeZone);
        double end = to >= dayEnd ? 1.0 : ShareOfDay(to, timeZone);

        TimeSpan total = session.ResetsAt - session.StartsAt;
        double partStart = (from - session.StartsAt) / total;
        double partEnd = (to - session.StartsAt) / total;
        double fill = ((session.PeakPercent / 100.0) - partStart) / (partEnd - partStart);

        return new HistorySegment(
            session, offset, end - offset, Math.Clamp(fill, 0.0, 1.0), IsMain: partEnd - partStart >= 0.5);
    }

    private static double ShareOfDay(DateTimeOffset value, TimeZoneInfo timeZone) =>
        TimeZoneInfo.ConvertTime(value, timeZone).TimeOfDay / TimeSpan.FromDays(1);

    private static DateTimeOffset LocalMidnight(DateOnly day, TimeZoneInfo timeZone)
    {
        DateTime midnight = day.ToDateTime(TimeOnly.MinValue);
        return new DateTimeOffset(midnight, timeZone.GetUtcOffset(midnight));
    }
}
