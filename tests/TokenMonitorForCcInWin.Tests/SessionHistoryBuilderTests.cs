using TokenMonitorForCcInWin.Core.Calculation;
using TokenMonitorForCcInWin.Core.Models;
using Xunit;

namespace TokenMonitorForCcInWin.Tests;

/// <summary>
/// Tests for deriving sessions from snapshots (ported from tests/test_history.py of the original).
/// </summary>
public class SessionHistoryBuilderTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 21, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Reset = Start.AddHours(5);
    private static readonly DateTimeOffset WeeklyReset = Start.AddDays(3);
    private static readonly DateTimeOffset Later = Start.AddDays(1);

    [Fact]
    public void Build_WithoutRecords_IsEmpty() => Assert.Empty(SessionHistoryBuilder.Build([], Later));

    [Fact]
    public void Build_JitteredResets_StayOneSessionWithFullMinute()
    {
        SessionHistoryEntry session = Assert.Single(SessionHistoryBuilder.Build(
            [Record(10, 10, reset: Reset.AddMilliseconds(-400)), Record(20, 20)], Later));

        Assert.Equal(Start, session.StartsAt);
        Assert.Equal(Reset, session.ResetsAt);
    }

    [Fact]
    public void Build_AdjacentWindows_AreSeparateAndSorted()
    {
        IReadOnlyList<SessionHistoryEntry> sessions = SessionHistoryBuilder.Build(
            [Record(310, 5, reset: Reset.AddHours(5)), Record(10, 40)], Later);

        Assert.Equal([40.0, 5.0], sessions.Select(s => s.PeakPercent));
        Assert.Equal([Start, Reset], sessions.Select(s => s.StartsAt));
    }

    [Fact]
    public void Build_OutdatedLowValue_DoesNotLowerPeakOrCurve()
    {
        SessionHistoryEntry session = Assert.Single(SessionHistoryBuilder.Build(
            [Record(60, 85), Record(70, 65), Record(80, 85)], Later));

        Assert.Equal(85.0, session.PeakPercent);
        Assert.Equal([85.0, 85.0, 85.0], session.Usage.Select(p => p.Y));
    }

    [Fact]
    public void Build_KeepsLastValuePerChartBucket()
    {
        SessionHistoryEntry session = Assert.Single(SessionHistoryBuilder.Build(
            [Record(0, 2), Record(2, 4), Record(150, 50)], Later));

        Assert.Equal([new ChartPoint(0.0067, 4.0), new ChartPoint(0.5, 50.0)], session.Usage);
    }

    [Fact]
    public void Build_WeeklyDelta_IsRiseDuringSession()
    {
        SessionHistoryEntry session = Assert.Single(SessionHistoryBuilder.Build(
            [Record(0, 1, weekly: 40), Record(60, 30, weekly: 48)], Later));

        Assert.Equal(8.0, session.WeeklyDeltaPercent);
    }

    [Fact]
    public void Build_WeeklyDelta_IgnoresOutdatedStartValue()
    {
        IReadOnlyList<SessionHistoryEntry> sessions = SessionHistoryBuilder.Build(
        [
            Record(10, 50, weekly: 40),
            Record(301, 1, weekly: 30, reset: Reset.AddHours(5)),
            Record(360, 20, weekly: 45, reset: Reset.AddHours(5)),
        ], Later);

        Assert.Equal(5.0, sessions[1].WeeklyDeltaPercent);
    }

    [Fact]
    public void Build_WeeklyDelta_IsNullAcrossWeeklyResetOrWithoutData()
    {
        SessionHistoryEntry crossing = Assert.Single(SessionHistoryBuilder.Build(
            [Record(0, 1, weekly: 90), Record(60, 9, weekly: 2, weeklyReset: WeeklyReset.AddDays(7))], Later));
        SessionHistoryEntry missing = Assert.Single(SessionHistoryBuilder.Build([Record(0, 1)], Later));

        Assert.Null(crossing.WeeklyDeltaPercent);
        Assert.Null(missing.WeeklyDeltaPercent);
    }

    [Fact]
    public void Build_IsCurrent_OnlyBeforeReset()
    {
        SnapshotRecord[] records = [Record(0, 1)];

        Assert.True(Assert.Single(SessionHistoryBuilder.Build(records, Reset.AddMinutes(-1))).IsCurrent);
        Assert.False(Assert.Single(SessionHistoryBuilder.Build(records, Reset)).IsCurrent);
    }

    private static SnapshotRecord Record(
        double minute, double percent, double? weekly = null,
        DateTimeOffset? reset = null, DateTimeOffset? weeklyReset = null) => new()
    {
        Timestamp = Start.AddMinutes(minute),
        FiveHourUtilization = percent / 100.0,
        FiveHourResetsAt = reset ?? Reset,
        SevenDayAllUtilization = weekly / 100.0,
        SevenDayAllResetsAt = weekly is null ? null : weeklyReset ?? WeeklyReset,
    };
}
