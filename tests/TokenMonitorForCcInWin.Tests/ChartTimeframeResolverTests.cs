using TokenMonitorForCcInWin.Core.Calculation;
using TokenMonitorForCcInWin.Core.Models;

namespace TokenMonitorForCcInWin.Tests;

/// <summary>
/// Tests for picking the time frame of the chart series.
/// </summary>
public sealed class ChartTimeframeResolverTests
{
    private static ChartSeries MakeSeries(string label) => new()
    {
        ElapsedRatio = 0.0,
        Usage = Array.Empty<ChartPoint>(),
        Projection = Array.Empty<ChartPoint>(),
        LabelStart = label,
    };

    [Fact]
    public void Resolve_KnownTimeframe_ReturnsMatchingChart()
    {
        ChartSeries fallback = MakeSeries("fallback");
        var charts = new Dictionary<string, ChartSeries>
        {
            ["7d"] = MakeSeries("7d"),
            ["24h"] = MakeSeries("24h"),
            ["7h"] = MakeSeries("7h"),
        };

        ChartSeries result = ChartTimeframeResolver.Resolve(charts, fallback, "24h");

        Assert.Equal("24h", result.LabelStart);
    }

    [Fact]
    public void Resolve_UnknownTimeframe_ReturnsFallback()
    {
        ChartSeries fallback = MakeSeries("fallback");
        var charts = new Dictionary<string, ChartSeries> { ["7d"] = MakeSeries("7d") };

        ChartSeries result = ChartTimeframeResolver.Resolve(charts, fallback, "24h");

        Assert.Same(fallback, result);
    }

    [Fact]
    public void Resolve_NullCharts_ReturnsFallback()
    {
        ChartSeries fallback = MakeSeries("fallback");

        ChartSeries result = ChartTimeframeResolver.Resolve(null, fallback, "7d");

        Assert.Same(fallback, result);
    }
}
