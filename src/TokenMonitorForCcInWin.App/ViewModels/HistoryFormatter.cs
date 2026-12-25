using System.Globalization;
using TokenMonitorForCcInWin.App.Localization;
using TokenMonitorForCcInWin.Core.Models;

namespace TokenMonitorForCcInWin.App.ViewModels;

/// <summary>
/// Texts of the session history in the active language.
/// </summary>
internal static class HistoryFormatter
{
    /// <summary>Date without weekday, e.g. "Dec 21".</summary>
    public static string Date(DateOnly date) => Format(date, "History.DateFormat");

    /// <summary>Short day label of the week grid, e.g. "Mon 21".</summary>
    public static string GridDay(DateOnly date) => Format(date, "History.GridDayFormat");

    /// <summary>Weekday, date and time range of a session.</summary>
    public static string DayAndWindow(SessionHistoryEntry session, TimeZoneInfo timeZone)
    {
        DateTime start = TimeZoneInfo.ConvertTime(session.StartsAt, timeZone).DateTime;
        return $"{Format(DateOnly.FromDateTime(start), "History.DayFormat")} · "
            + $"{Time(session.StartsAt, timeZone)}–{Time(session.ResetsAt, timeZone)}";
    }

    /// <summary>Local time of day, e.g. "14:00".</summary>
    public static string Time(DateTimeOffset value, TimeZoneInfo timeZone) =>
        TimeZoneInfo.ConvertTime(value, timeZone).ToString("HH:mm", CultureInfo.CurrentCulture);

    /// <summary>Percentage without decimals.</summary>
    public static string Percent(double value) =>
        Math.Round(value, MidpointRounding.AwayFromZero).ToString("0", CultureInfo.CurrentCulture) + "%";

    /// <summary>Peak usage, marked with a warning sign at the limit.</summary>
    public static string Peak(SessionHistoryEntry session, bool isAtLimit) =>
        (isAtLimit ? "⚠ " : string.Empty) + Percent(session.PeakPercent);

    /// <summary>Short text for the share of the weekly limit, e.g. "Wk +8%".</summary>
    public static string WeeklyShort(SessionHistoryEntry session) => Loc.T("History.WeekShort", WeeklyDelta(session));

    /// <summary>Full description for tooltip and screen reader.</summary>
    public static string Describe(SessionHistoryEntry session, bool isAtLimit, TimeZoneInfo timeZone)
    {
        string running = session.IsCurrent ? $" ({Loc.T("History.Running")})" : string.Empty;
        string atLimit = isAtLimit ? $" ⚠ {Loc.T("History.AtLimit")}" : string.Empty;
        return string.Join(Environment.NewLine,
            DayAndWindow(session, timeZone) + running,
            Loc.T("History.Peak", Percent(session.PeakPercent)) + atLimit,
            Loc.T("History.WeeklyShare", WeeklyDelta(session)));
    }

    private static string WeeklyDelta(SessionHistoryEntry session) =>
        session.WeeklyDeltaPercent is { } delta ? "+" + Percent(delta) : Loc.T("Common.NoValue");

    // Via DateTime, because DateOnly throws on time characters in the format of a custom language file
    private static string Format(DateOnly date, string formatKey) =>
        date.ToDateTime(TimeOnly.MinValue).ToString(Loc.T(formatKey), CultureInfo.CurrentCulture);
}
