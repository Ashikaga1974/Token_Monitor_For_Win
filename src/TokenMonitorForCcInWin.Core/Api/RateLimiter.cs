namespace TokenMonitorForCcInWin.Core.Api;

/// <summary>
/// Manages the HTTP 429 backoff for API requests with exponential growth (60s up to max. 300s).
/// Port of the global rate limit state from backend/client.py, here as a testable instance.
/// </summary>
public sealed class RateLimiter
{
    private readonly TimeProvider _timeProvider;
    private DateTimeOffset _rateLimitedUntil = DateTimeOffset.MinValue;
    private int _consecutiveRateLimits;

    /// <summary>
    /// Creates a rate limiter. The TimeProvider allows deterministic tests.
    /// </summary>
    public RateLimiter(TimeProvider? timeProvider = null)
    {
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <summary>
    /// Remaining wait time of the active backoff in seconds (0 if none is active).
    /// </summary>
    public double RemainingSeconds
    {
        get
        {
            double remaining = (_rateLimitedUntil - _timeProvider.GetUtcNow()).TotalSeconds;
            return Math.Max(0.0, remaining);
        }
    }

    /// <summary>
    /// Whether a backoff is currently active.
    /// </summary>
    public bool IsRateLimited => RemainingSeconds > 0.0;

    /// <summary>
    /// Resets an active backoff (e.g. on a manual refresh by the user).
    /// </summary>
    public void Reset()
    {
        _rateLimitedUntil = DateTimeOffset.MinValue;
        _consecutiveRateLimits = 0;
    }

    /// <summary>
    /// Registers a 429 response and activates the backoff.
    /// Exponential growth (60s, 120s, 240s, capped at 300s), but at least the Retry-After value.
    /// </summary>
    public void RegisterRateLimit(int retryAfterSeconds)
    {
        _consecutiveRateLimits++;
        double expBackoff = Math.Min(60.0 * Math.Pow(2, _consecutiveRateLimits - 1), 300.0);
        double effectiveBackoff = Math.Max(expBackoff, retryAfterSeconds);
        effectiveBackoff = Math.Min(Math.Max(60.0, effectiveBackoff), 300.0);
        _rateLimitedUntil = _timeProvider.GetUtcNow().AddSeconds(effectiveBackoff);
    }

    /// <summary>
    /// Registers a successful request and resets the counter of consecutive rate limits.
    /// </summary>
    public void RegisterSuccess()
    {
        _consecutiveRateLimits = 0;
    }
}
