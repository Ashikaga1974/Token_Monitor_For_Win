namespace TokenMonitorForCcInWin.Core.Models;

/// <summary>
/// Overall result of an evaluation across all limits.
/// Matches the dictionary returned by refresh_and_compute_stats in the Python backend.
/// </summary>
public sealed record UsageStats
{
    /// <summary>
    /// Time of the evaluation.
    /// </summary>
    public required DateTimeOffset Timestamp { get; init; }

    /// <summary>
    /// Whether an active Claude Code session was detected.
    /// </summary>
    public required bool IsActive { get; init; }

    /// <summary>
    /// Number of Claude Code instances currently running (native CLI and VS Code sessions).
    /// </summary>
    public int ActiveSessionCount { get; init; }

    /// <summary>
    /// Whether an API backoff is currently active.
    /// </summary>
    public required bool IsRateLimited { get; init; }

    /// <summary>
    /// Remaining backoff time in seconds.
    /// </summary>
    public required int RateLimitRemainingSeconds { get; init; }

    /// <summary>
    /// Model currently in use, if it can be determined.
    /// </summary>
    public ModelInfo? Model { get; init; }

    /// <summary>
    /// Models of the running instances with their instance count, most used first.
    /// Empty if no instance could be mapped to a transcript.
    /// </summary>
    public IReadOnlyList<ModelUsage> Models { get; init; } = [];

    /// <summary>
    /// Metrics of the 5-hour session limit.
    /// </summary>
    public BurnMetrics? Session { get; init; }

    /// <summary>
    /// Metrics of the 7-day overall limit.
    /// </summary>
    public BurnMetrics? Weekly { get; init; }

    /// <summary>
    /// Metrics of the 7-day Sonnet limit.
    /// </summary>
    public BurnMetrics? WeeklySonnet { get; init; }

    /// <summary>
    /// Error message if no data was available.
    /// </summary>
    public string? Error { get; init; }
}
