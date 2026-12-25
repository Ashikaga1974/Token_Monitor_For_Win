using TokenMonitorForCcInWin.Core.Models;

namespace TokenMonitorForCcInWin.App.ViewModels;

/// <summary>
/// Usage curve and texts of the selected session.
/// </summary>
/// <param name="Title">Day and time range.</param>
/// <param name="Summary">Peak usage and share of the weekly limit.</param>
/// <param name="Chart">Usage curve.</param>
/// <param name="Severity">Critical if the session reached the warning threshold.</param>
/// <param name="StartLabel">Start time for the chart axis.</param>
/// <param name="EndLabel">End time for the chart axis.</param>
public sealed record HistoryDetail(
    string Title, string Summary, ChartSeries Chart, ChartSeverity Severity, string StartLabel, string EndLabel);
