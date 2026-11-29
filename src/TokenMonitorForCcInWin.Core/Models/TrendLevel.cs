namespace TokenMonitorForCcInWin.Core.Models;

/// <summary>
/// Classification of the usage trend based on the burn rate (percentage points per hour).
/// </summary>
public enum TrendLevel
{
    /// <summary>No active session, the burn rate is not calculated.</summary>
    Idle,

    /// <summary>Burn rate below 5 %/h.</summary>
    Low,

    /// <summary>Burn rate between 5 and 15 %/h.</summary>
    Moderate,

    /// <summary>Burn rate between 15 and 30 %/h.</summary>
    High,

    /// <summary>Burn rate of 30 %/h or more.</summary>
    Critical,
}
