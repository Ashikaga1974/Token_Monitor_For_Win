namespace TokenMonitorForCcInWin.Core.Models;

/// <summary>
/// A point of a chart series in normalized coordinates.
/// X is between 0.0 and 1.0 (time axis), Y is the utilization in percent.
/// </summary>
public readonly record struct ChartPoint(double X, double Y);
