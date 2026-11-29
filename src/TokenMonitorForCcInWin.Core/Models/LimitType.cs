namespace TokenMonitorForCcInWin.Core.Models;

/// <summary>
/// Type of usage limit an evaluation refers to.
/// Matches the limit_type strings of the Python backend ("session", "weekly", "weekly_sonnet").
/// </summary>
public enum LimitType
{
    /// <summary>5-hour session limit (five_hour).</summary>
    Session,

    /// <summary>7-day overall limit (seven_day).</summary>
    Weekly,

    /// <summary>7-day limit specific to Sonnet (seven_day_sonnet).</summary>
    WeeklySonnet,
}
