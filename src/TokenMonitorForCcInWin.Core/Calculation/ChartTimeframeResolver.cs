using TokenMonitorForCcInWin.Core.Models;

namespace TokenMonitorForCcInWin.Core.Calculation;

/// <summary>
/// Picks the chart series to display for a timeframe (7h/24h/7d) from the computed
/// alternative series and falls back to the primary series. Matches the activeWeeklyChart logic
/// of the original QML version.
/// </summary>
public static class ChartTimeframeResolver
{
    /// <summary>
    /// Returns the chart series for the timeframe key, or the primary series as a fallback
    /// if the dictionary is missing or does not contain the key.
    /// </summary>
    public static ChartSeries Resolve(
        IReadOnlyDictionary<string, ChartSeries>? charts,
        ChartSeries fallback,
        string timeframe)
    {
        if (charts is not null && charts.TryGetValue(timeframe, out ChartSeries? match))
        {
            return match;
        }

        return fallback;
    }
}
