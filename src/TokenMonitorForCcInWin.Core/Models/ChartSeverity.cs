namespace TokenMonitorForCcInWin.Core.Models;

/// <summary>
/// Warning level for the color display of a burn chart.
/// </summary>
public enum ChartSeverity
{
    /// <summary>
    /// Usage is within the target pace (neutral color).
    /// </summary>
    Normal,

    /// <summary>
    /// Usage is above the target pace (warning color).
    /// </summary>
    Warning,

    /// <summary>
    /// Limit is expected to be reached before the reset (critical color).
    /// </summary>
    Critical,
}
