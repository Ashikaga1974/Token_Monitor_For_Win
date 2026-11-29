using TokenMonitorForCcInWin.Core.Models;

namespace TokenMonitorForCcInWin.Core.Calculation;

/// <summary>
/// Derives from the burn metrics whether an active "exhausted before reset" alarm should be
/// shown. Builds on the existing chart warning level, but suppresses the alarm when the session
/// is inactive. Without ongoing usage there is no meaningful exhaustion forecast.
/// </summary>
public static class ExhaustionAlarmResolver
{
    /// <summary>
    /// Critical if the limit is expected to be reached before the reset. Warning if usage is
    /// above the target pace. Otherwise neutral (no alarm). Always neutral for an inactive session.
    /// </summary>
    public static ChartSeverity Resolve(BurnMetrics metrics)
    {
        if (!metrics.IsActive)
        {
            return ChartSeverity.Normal;
        }

        return ChartSeverityResolver.Resolve(metrics.Hits100BeforeReset, metrics.PaceStatus);
    }
}
