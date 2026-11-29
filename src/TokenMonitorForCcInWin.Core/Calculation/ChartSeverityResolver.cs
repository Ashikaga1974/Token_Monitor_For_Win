using TokenMonitorForCcInWin.Core.Models;

namespace TokenMonitorForCcInWin.Core.Calculation;

/// <summary>
/// Derives the color warning level of a burn chart from the exhaustion projection and
/// the comparison against the target pace.
/// </summary>
public static class ChartSeverityResolver
{
    /// <summary>
    /// Critical if the limit is reached before the reset. Otherwise a warning if usage
    /// is above the target pace. Neutral in all other cases.
    /// </summary>
    public static ChartSeverity Resolve(bool hits100BeforeReset, PaceStatus paceStatus)
    {
        if (hits100BeforeReset)
        {
            return ChartSeverity.Critical;
        }

        if (paceStatus == PaceStatus.AheadOfPace)
        {
            return ChartSeverity.Warning;
        }

        return ChartSeverity.Normal;
    }
}
