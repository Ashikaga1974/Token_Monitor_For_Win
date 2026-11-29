namespace TokenMonitorForCcInWin.Core.Models;

/// <summary>
/// Comparison of actual usage against the linear target pace of the billing window.
/// </summary>
public enum PaceStatus
{
    /// <summary>Usage is in the expected range (± 5 % buffer).</summary>
    OnPace,

    /// <summary>Usage is above the target pace.</summary>
    AheadOfPace,

    /// <summary>Usage is below the target pace.</summary>
    BehindPace,
}
