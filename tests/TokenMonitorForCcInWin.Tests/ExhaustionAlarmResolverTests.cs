using TokenMonitorForCcInWin.Core.Calculation;
using TokenMonitorForCcInWin.Core.Models;

namespace TokenMonitorForCcInWin.Tests;

/// <summary>
/// Tests for deciding whether an "exhausted before reset" alarm is shown.
/// </summary>
public sealed class ExhaustionAlarmResolverTests
{
    [Fact]
    public void Resolve_LimitVorReset_IstKritisch()
    {
        BurnMetrics metrics = Metrics(isActive: true, hits100: true, pace: PaceStatus.AheadOfPace);

        Assert.Equal(ChartSeverity.Critical, ExhaustionAlarmResolver.Resolve(metrics));
    }

    [Fact]
    public void Resolve_UeberSollTempoAberKeinTreffer_IstWarnung()
    {
        BurnMetrics metrics = Metrics(isActive: true, hits100: false, pace: PaceStatus.AheadOfPace);

        Assert.Equal(ChartSeverity.Warning, ExhaustionAlarmResolver.Resolve(metrics));
    }

    [Fact]
    public void Resolve_ImSollTempo_IstNeutral()
    {
        BurnMetrics metrics = Metrics(isActive: true, hits100: false, pace: PaceStatus.OnPace);

        Assert.Equal(ChartSeverity.Normal, ExhaustionAlarmResolver.Resolve(metrics));
    }

    [Fact]
    public void Resolve_InaktiveSitzung_UnterdruecktAlarmTrotzTreffer()
    {
        BurnMetrics metrics = Metrics(isActive: false, hits100: true, pace: PaceStatus.AheadOfPace);

        Assert.Equal(ChartSeverity.Normal, ExhaustionAlarmResolver.Resolve(metrics));
    }

    private static BurnMetrics Metrics(bool isActive, bool hits100, PaceStatus pace) => new()
    {
        Utilization = 90,
        BudgetPace = 50,
        PaceStatus = pace,
        BurnRatePctPerHour = 20,
        Trend = TrendLevel.Idle,
        IsActive = isActive,
        EstimatedMinutesTo100 = 30,
        ResetsInMinutes = 120,
        ResetsAt = DateTimeOffset.UtcNow.AddHours(2),
        Hits100BeforeReset = hits100,
        Chart = new ChartSeries { ElapsedRatio = 0, Usage = [], Projection = [] },
    };
}
