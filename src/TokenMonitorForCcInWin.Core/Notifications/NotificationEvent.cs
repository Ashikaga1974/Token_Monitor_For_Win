namespace TokenMonitorForCcInWin.Core.Notifications;

/// <summary>
/// A threshold notification to be raised for a limit.
/// </summary>
/// <param name="LimitLabel">Display name of the limit (e.g. "Session", "Woche").</param>
/// <param name="Threshold">Exceeded threshold in percent.</param>
/// <param name="Utilization">Current utilization in percent at the time it was raised.</param>
public sealed record NotificationEvent(string LimitLabel, int Threshold, double Utilization);
