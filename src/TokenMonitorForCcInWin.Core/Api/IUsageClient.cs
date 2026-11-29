namespace TokenMonitorForCcInWin.Core.Api;

/// <summary>
/// Abstraction over the Anthropic usage API, including rate limit state.
/// </summary>
public interface IUsageClient
{
    /// <summary>
    /// Whether a 429 backoff is currently active.
    /// </summary>
    bool IsRateLimited { get; }

    /// <summary>
    /// Remaining backoff time in seconds.
    /// </summary>
    int RateLimitRemainingSeconds { get; }

    /// <summary>
    /// Resets an active backoff.
    /// </summary>
    void ResetRateLimit();

    /// <summary>
    /// Fetches the current usage from the API.
    /// </summary>
    Task<UsageApiResponse> FetchUsageAsync(CancellationToken cancellationToken = default);
}
