namespace TokenMonitorForCcInWin.Core.Models;

/// <summary>
/// A stored usage snapshot. Depending on the source, utilization values are stored either
/// as a fraction (0.0 to 1.0) or as a percentage. The calculation normalizes this.
/// Matches the SnapshotRecord dataclass of the Python backend.
/// </summary>
public sealed record SnapshotRecord
{
    /// <summary>
    /// Time of the measurement (UTC).
    /// </summary>
    public required DateTimeOffset Timestamp { get; init; }

    /// <summary>
    /// Utilization of the 5-hour session limit.
    /// </summary>
    public double? FiveHourUtilization { get; init; }

    /// <summary>
    /// Reset time of the 5-hour session limit.
    /// </summary>
    public DateTimeOffset? FiveHourResetsAt { get; init; }

    /// <summary>
    /// Utilization of the 7-day overall limit.
    /// </summary>
    public double? SevenDayAllUtilization { get; init; }

    /// <summary>
    /// Reset time of the 7-day overall limit.
    /// </summary>
    public DateTimeOffset? SevenDayAllResetsAt { get; init; }

    /// <summary>
    /// Utilization of the 7-day Sonnet limit.
    /// </summary>
    public double? SevenDaySonnetUtilization { get; init; }

    /// <summary>
    /// Reset time of the 7-day Sonnet limit.
    /// </summary>
    public DateTimeOffset? SevenDaySonnetResetsAt { get; init; }

    /// <summary>
    /// Raw data of the API/statusline response (for model detection and diagnostics).
    /// </summary>
    public string? RawResponse { get; init; }
}
