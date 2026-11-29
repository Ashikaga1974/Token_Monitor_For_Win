namespace TokenMonitorForCcInWin.Core.Models;

/// <summary>
/// A chart series made of a usage curve and a linear projection, both in normalized
/// coordinates. Matches the chart dictionaries of the Python backend.
/// </summary>
public sealed record ChartSeries
{
    /// <summary>
    /// Share of the window time that has already elapsed (0.0 to 1.0).
    /// </summary>
    public required double ElapsedRatio { get; init; }

    /// <summary>
    /// Smoothed usage points up to now.
    /// </summary>
    public required IReadOnlyList<ChartPoint> Usage { get; init; }

    /// <summary>
    /// Projection line from now until exhaustion or the end of the window.
    /// </summary>
    public required IReadOnlyList<ChartPoint> Projection { get; init; }

    /// <summary>
    /// Label at the start of the axis (e.g. "Start" or "-7h").
    /// </summary>
    public string? LabelStart { get; init; }

    /// <summary>
    /// Label at the end of the axis (e.g. "Reset" or "Now").
    /// </summary>
    public string? LabelEnd { get; init; }
}
