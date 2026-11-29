namespace TokenMonitorForCcInWin.Core.Api;

/// <summary>
/// A single limit from the usage API response. Utilization is kept exactly as delivered
/// (can be a fraction or a percentage). StatsService does the normalization.
/// </summary>
public sealed record UsageLimitDto(double? Utilization, DateTimeOffset? ResetsAt);

/// <summary>
/// Parsed response of the Anthropic OAuth usage API, including the raw text for model detection.
/// </summary>
public sealed record UsageApiResponse
{
    /// <summary>
    /// 5-hour session limit.
    /// </summary>
    public UsageLimitDto? FiveHour { get; init; }

    /// <summary>
    /// 7-day overall limit.
    /// </summary>
    public UsageLimitDto? SevenDay { get; init; }

    /// <summary>
    /// 7-day Sonnet limit.
    /// </summary>
    public UsageLimitDto? SevenDaySonnet { get; init; }

    /// <summary>
    /// Unmodified raw JSON text of the response.
    /// </summary>
    public string RawJson { get; init; } = string.Empty;
}
