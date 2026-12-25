namespace TokenMonitorForCcInWin.Core.Models;

/// <summary>
/// A single 5-hour session derived from the stored snapshots.
/// </summary>
public sealed record SessionHistoryEntry
{
    /// <summary>
    /// Start of the 5-hour window (UTC).
    /// </summary>
    public required DateTimeOffset StartsAt { get; init; }

    /// <summary>
    /// End of the 5-hour window (UTC), rounded to the full minute.
    /// </summary>
    public required DateTimeOffset ResetsAt { get; init; }

    /// <summary>
    /// Whether the window is still running.
    /// </summary>
    public required bool IsCurrent { get; init; }

    /// <summary>
    /// Highest recorded usage of the session in percent.
    /// </summary>
    public required double PeakPercent { get; init; }

    /// <summary>
    /// Rise of the weekly limit during the session in percentage points, or null if it cannot be determined.
    /// </summary>
    public double? WeeklyDeltaPercent { get; init; }

    /// <summary>
    /// Usage curve of the session (X = position in the window, Y = percent).
    /// </summary>
    public required IReadOnlyList<ChartPoint> Usage { get; init; }
}
