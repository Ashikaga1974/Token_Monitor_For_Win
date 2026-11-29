namespace TokenMonitorForCcInWin.Core.Api;

/// <summary>
/// Thrown when a usage request is skipped because an HTTP 429 backoff is active,
/// or when the API responds with 429.
/// </summary>
public sealed class RateLimitedException : Exception
{
    /// <summary>
    /// Creates the exception with the remaining wait time.
    /// </summary>
    public RateLimitedException(int remainingSeconds)
        : base($"Rate-Limit aktiv (HTTP 429). Backoff für {remainingSeconds}s.")
    {
        RemainingSeconds = remainingSeconds;
    }

    /// <summary>
    /// Remaining backoff time in seconds.
    /// </summary>
    public int RemainingSeconds { get; }
}
