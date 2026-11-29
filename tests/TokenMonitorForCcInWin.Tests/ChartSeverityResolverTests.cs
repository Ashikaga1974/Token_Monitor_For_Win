using TokenMonitorForCcInWin.Core.Calculation;
using TokenMonitorForCcInWin.Core.Models;

namespace TokenMonitorForCcInWin.Tests;

/// <summary>
/// Tests for deriving the chart warning level.
/// </summary>
public sealed class ChartSeverityResolverTests
{
    [Theory]
    [InlineData(PaceStatus.OnPace)]
    [InlineData(PaceStatus.AheadOfPace)]
    [InlineData(PaceStatus.BehindPace)]
    public void Resolve_Hits100_ReturnsCritical(PaceStatus paceStatus)
    {
        // Exhaustion before reset takes priority over the pace status
        Assert.Equal(ChartSeverity.Critical, ChartSeverityResolver.Resolve(true, paceStatus));
    }

    [Fact]
    public void Resolve_AheadOfPaceWithoutHit_ReturnsWarning()
    {
        Assert.Equal(ChartSeverity.Warning, ChartSeverityResolver.Resolve(false, PaceStatus.AheadOfPace));
    }

    [Theory]
    [InlineData(PaceStatus.OnPace)]
    [InlineData(PaceStatus.BehindPace)]
    public void Resolve_OnOrBehindPace_ReturnsNormal(PaceStatus paceStatus)
    {
        Assert.Equal(ChartSeverity.Normal, ChartSeverityResolver.Resolve(false, paceStatus));
    }
}
