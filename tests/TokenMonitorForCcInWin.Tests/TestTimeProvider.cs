namespace TokenMonitorForCcInWin.Tests;

/// <summary>
/// Controllable TimeProvider for deterministic time in tests.
/// </summary>
internal sealed class TestTimeProvider : TimeProvider
{
    private DateTimeOffset _now;

    public TestTimeProvider(DateTimeOffset start) => _now = start;

    public override DateTimeOffset GetUtcNow() => _now;

    /// <summary>
    /// Moves the simulated time forward by the given duration.
    /// </summary>
    public void Advance(TimeSpan by) => _now = _now.Add(by);
}
