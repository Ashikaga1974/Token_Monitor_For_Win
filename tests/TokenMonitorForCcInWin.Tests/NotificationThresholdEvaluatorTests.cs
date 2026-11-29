using TokenMonitorForCcInWin.Core.Models;
using TokenMonitorForCcInWin.Core.Notifications;

namespace TokenMonitorForCcInWin.Tests;

/// <summary>
/// Tests for detecting notification thresholds (edge trigger + debounce).
/// </summary>
public sealed class NotificationThresholdEvaluatorTests
{
    private static readonly int[] Thresholds = [80, 95];
    private static readonly DateTimeOffset Reset = new(2026, 10, 13, 18, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Evaluate_UnterSchwelle_LiefertKeineBenachrichtigung()
    {
        var evaluator = new NotificationThresholdEvaluator();
        UsageStats stats = StatsWithSession(70, Reset);

        Assert.Empty(evaluator.Evaluate(stats, Thresholds));
    }

    [Fact]
    public void Evaluate_SchwelleUeberschritten_LiefertEvent()
    {
        var evaluator = new NotificationThresholdEvaluator();
        UsageStats stats = StatsWithSession(82, Reset);

        IReadOnlyList<NotificationEvent> events = evaluator.Evaluate(stats, Thresholds);

        NotificationEvent evt = Assert.Single(events);
        Assert.Equal("Session", evt.LimitLabel);
        Assert.Equal(80, evt.Threshold);
        Assert.Equal(82, evt.Utilization);
    }

    [Fact]
    public void Evaluate_ZweiterRefreshUeberSchwelle_MeldetNichtErneut()
    {
        var evaluator = new NotificationThresholdEvaluator();
        evaluator.Evaluate(StatsWithSession(82, Reset), Thresholds);

        Assert.Empty(evaluator.Evaluate(StatsWithSession(85, Reset), Thresholds));
    }

    [Fact]
    public void Evaluate_UnterSchwelleGefallenDannWiederDarueber_MeldetErneut()
    {
        var evaluator = new NotificationThresholdEvaluator();
        evaluator.Evaluate(StatsWithSession(82, Reset), Thresholds);
        evaluator.Evaluate(StatsWithSession(70, Reset), Thresholds);

        IReadOnlyList<NotificationEvent> events = evaluator.Evaluate(StatsWithSession(83, Reset), Thresholds);

        Assert.Equal(80, Assert.Single(events).Threshold);
    }

    [Fact]
    public void Evaluate_MehrereSchwellenGleichzeitig_MeldetNurHoechste()
    {
        var evaluator = new NotificationThresholdEvaluator();

        IReadOnlyList<NotificationEvent> events = evaluator.Evaluate(StatsWithSession(97, Reset), Thresholds);

        Assert.Equal(95, Assert.Single(events).Threshold);
    }

    [Fact]
    public void Evaluate_NiedrigereSchwelleNachHoherer_MeldetNichtMehr()
    {
        var evaluator = new NotificationThresholdEvaluator();
        // A jump to 97 reports 95 and also disarms 80
        evaluator.Evaluate(StatsWithSession(97, Reset), Thresholds);

        Assert.Empty(evaluator.Evaluate(StatsWithSession(85, Reset), Thresholds));
    }

    [Fact]
    public void Evaluate_NeuerResetZyklus_MeldetErneut()
    {
        var evaluator = new NotificationThresholdEvaluator();
        evaluator.Evaluate(StatsWithSession(82, Reset), Thresholds);

        DateTimeOffset nextReset = Reset.AddHours(5);
        IReadOnlyList<NotificationEvent> events = evaluator.Evaluate(StatsWithSession(82, nextReset), Thresholds);

        Assert.Equal(80, Assert.Single(events).Threshold);
    }

    [Fact]
    public void Evaluate_SessionUndWoche_MeldetBeide()
    {
        var evaluator = new NotificationThresholdEvaluator();
        UsageStats stats = BaseStats() with
        {
            Session = Metrics(82, Reset),
            Weekly = Metrics(96, Reset),
        };

        IReadOnlyList<NotificationEvent> events = evaluator.Evaluate(stats, Thresholds);

        Assert.Contains(events, e => e is { LimitLabel: "Session", Threshold: 80 });
        Assert.Contains(events, e => e is { LimitLabel: "Woche", Threshold: 95 });
    }

    private static UsageStats StatsWithSession(double utilization, DateTimeOffset resetsAt) =>
        BaseStats() with { Session = Metrics(utilization, resetsAt) };

    private static UsageStats BaseStats() => new()
    {
        Timestamp = Reset.AddHours(-1),
        IsActive = true,
        IsRateLimited = false,
        RateLimitRemainingSeconds = 0,
    };

    private static BurnMetrics Metrics(double utilization, DateTimeOffset? resetsAt) => new()
    {
        Utilization = utilization,
        BudgetPace = 0,
        PaceStatus = PaceStatus.OnPace,
        BurnRatePctPerHour = 0,
        Trend = TrendLevel.Idle,
        IsActive = true,
        ResetsInMinutes = 0,
        ResetsAt = resetsAt,
        Hits100BeforeReset = false,
        Chart = new ChartSeries { ElapsedRatio = 0, Usage = [], Projection = [] },
    };
}
