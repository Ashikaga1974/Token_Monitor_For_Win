using TokenMonitorForCcInWin.Core.Api;
using Xunit;

namespace TokenMonitorForCcInWin.Tests;

/// <summary>
/// Tests for the HTTP 429 backoff. Port of test_rate_limit_backoff.
/// </summary>
public class RateLimiterTests
{
    [Fact]
    public void NewLimiter_IsNotRateLimited()
    {
        var limiter = new RateLimiter(new TestTimeProvider(DateTimeOffset.UnixEpoch));

        Assert.False(limiter.IsRateLimited);
        Assert.Equal(0.0, limiter.RemainingSeconds);
    }

    [Fact]
    public void RegisterRateLimit_ActivatesBackoffForAtLeast60Seconds()
    {
        var time = new TestTimeProvider(new DateTimeOffset(2026, 10, 10, 12, 0, 0, TimeSpan.Zero));
        var limiter = new RateLimiter(time);

        limiter.RegisterRateLimit(retryAfterSeconds: 0);

        Assert.True(limiter.IsRateLimited);
        Assert.True(limiter.RemainingSeconds >= 60.0);
    }

    [Fact]
    public void RegisterRateLimit_RespectsLargerRetryAfterUpToCap()
    {
        var time = new TestTimeProvider(new DateTimeOffset(2026, 10, 10, 12, 0, 0, TimeSpan.Zero));
        var limiter = new RateLimiter(time);

        // A Retry-After above the 300s cap is limited to 300s
        limiter.RegisterRateLimit(retryAfterSeconds: 999);

        Assert.True(limiter.RemainingSeconds <= 300.0);
        Assert.True(limiter.RemainingSeconds >= 299.0);
    }

    [Fact]
    public void Backoff_ExpiresAfterWaitTime()
    {
        var time = new TestTimeProvider(new DateTimeOffset(2026, 10, 10, 12, 0, 0, TimeSpan.Zero));
        var limiter = new RateLimiter(time);
        limiter.RegisterRateLimit(retryAfterSeconds: 0);

        time.Advance(TimeSpan.FromSeconds(61));

        Assert.False(limiter.IsRateLimited);
    }

    [Fact]
    public void Reset_ClearsActiveBackoff()
    {
        var time = new TestTimeProvider(new DateTimeOffset(2026, 10, 10, 12, 0, 0, TimeSpan.Zero));
        var limiter = new RateLimiter(time);
        limiter.RegisterRateLimit(retryAfterSeconds: 120);

        limiter.Reset();

        Assert.False(limiter.IsRateLimited);
    }
}
