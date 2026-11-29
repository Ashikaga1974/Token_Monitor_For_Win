namespace TokenMonitorForCcInWin.Core.Models;

/// <summary>
/// Computed utilization, projection and visualization data for a single limit.
/// Matches the dictionary returned by calculate_burn_metrics in the Python backend.
/// </summary>
public sealed record BurnMetrics
{
    /// <summary>
    /// Current utilization in percent (0 to 100), rounded to one decimal place.
    /// </summary>
    public required double Utilization { get; init; }

    /// <summary>
    /// Target pace of the window in percent (linear time budget).
    /// </summary>
    public required double BudgetPace { get; init; }

    /// <summary>
    /// Comparison of usage against the target pace.
    /// </summary>
    public required PaceStatus PaceStatus { get; init; }

    /// <summary>
    /// Burn rate in percentage points per hour.
    /// </summary>
    public required double BurnRatePctPerHour { get; init; }

    /// <summary>
    /// Trend classification of the burn rate.
    /// </summary>
    public required TrendLevel Trend { get; init; }

    /// <summary>
    /// Whether an active Claude Code session is currently detected.
    /// </summary>
    public required bool IsActive { get; init; }

    /// <summary>
    /// Estimated minutes until 100 % utilization, or null if no projection is possible.
    /// </summary>
    public int? EstimatedMinutesTo100 { get; init; }

    /// <summary>
    /// Minutes until the window resets.
    /// </summary>
    public required int ResetsInMinutes { get; init; }

    /// <summary>
    /// Time of the reset, or null if there is no active window.
    /// </summary>
    public DateTimeOffset? ResetsAt { get; init; }

    /// <summary>
    /// Whether 100 % is expected to be reached before the reset.
    /// </summary>
    public required bool Hits100BeforeReset { get; init; }

    /// <summary>
    /// Primary chart series (usage + projection over the whole window).
    /// </summary>
    public required ChartSeries Chart { get; init; }

    /// <summary>
    /// Alternative chart series with the keys "7d", "24h", "7h" and "1M".
    /// </summary>
    public IReadOnlyDictionary<string, ChartSeries>? Charts { get; init; }
}
