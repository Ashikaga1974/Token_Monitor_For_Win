using TokenMonitorForCcInWin.Core.Calculation;
using TokenMonitorForCcInWin.Core.Models;
using Xunit;

namespace TokenMonitorForCcInWin.Tests;

/// <summary>
/// Tests for the week grid (ported from tests/qml/tst_history_logic.qml of the original).
/// </summary>
public class HistoryCalendarTests
{
    private static readonly TimeZoneInfo Berlin = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");
    private static readonly DateOnly Day = new(2026, 12, 21);

    [Theory]
    [InlineData("2026-12-25", DayOfWeek.Monday, "2026-12-21")]
    [InlineData("2026-12-25", DayOfWeek.Sunday, "2026-12-20")]
    [InlineData("2026-12-27", DayOfWeek.Monday, "2026-12-21")]
    public void StartOfWeek_FollowsFirstDay(string date, DayOfWeek firstDay, string expected) =>
        Assert.Equal(DateOnly.Parse(expected), HistoryCalendar.StartOfWeek(DateOnly.Parse(date), firstDay));

    [Fact]
    public void SegmentsForDay_WithinOneDay()
    {
        HistorySegment segment = Assert.Single(HistoryCalendar.SegmentsForDay([Session(Day, 6, 40)], Day, Berlin));

        Assert.Equal(0.25, segment.Offset, 6);
        Assert.Equal(5 / 24.0, segment.Extent, 6);
        Assert.Equal(0.4, segment.Fill, 6);
        Assert.True(segment.IsMain);
    }

    [Fact]
    public void SegmentsForDay_AcrossMidnight_ContinuesUsageBar()
    {
        SessionHistoryEntry[] sessions = [Session(Day, 22, 70)];

        HistorySegment first = Assert.Single(HistoryCalendar.SegmentsForDay(sessions, Day, Berlin));
        HistorySegment second = Assert.Single(HistoryCalendar.SegmentsForDay(sessions, Day.AddDays(1), Berlin));

        Assert.Equal(2 / 24.0, first.Extent, 6);
        Assert.Equal(1.0, first.Fill, 6);
        Assert.False(first.IsMain);
        Assert.Equal(0.0, second.Offset, 6);
        Assert.Equal(3 / 24.0, second.Extent, 6);
        Assert.Equal(0.5, second.Fill, 6);
        Assert.True(second.IsMain);
    }

    [Fact]
    public void SegmentsForDay_EndingAtMidnight_HasNoSecondSegment()
    {
        SessionHistoryEntry[] sessions = [Session(Day, 19, 10)];

        HistorySegment segment = Assert.Single(HistoryCalendar.SegmentsForDay(sessions, Day, Berlin));

        Assert.Equal(1.0, segment.Offset + segment.Extent, 6);
        Assert.Empty(HistoryCalendar.SegmentsForDay(sessions, Day.AddDays(1), Berlin));
    }

    [Theory]
    [InlineData("2026-10-25")] // 25h, clocks go back
    [InlineData("2026-03-29")] // 23h, clocks go forward
    public void SegmentsForDay_OnClockChange_EndsAtMidnight(string date)
    {
        DateOnly day = DateOnly.Parse(date);
        SessionHistoryEntry[] sessions = [Session(day, 21, 50)];

        HistorySegment first = Assert.Single(HistoryCalendar.SegmentsForDay(sessions, day, Berlin));
        HistorySegment second = Assert.Single(HistoryCalendar.SegmentsForDay(sessions, day.AddDays(1), Berlin));

        Assert.Equal(21 / 24.0, first.Offset, 6);
        Assert.Equal(3 / 24.0, first.Extent, 6);
        Assert.Equal(2 / 24.0, second.Extent, 6);
    }

    [Fact]
    public void SessionsStartingBetween_ExcludesEndDay()
    {
        SessionHistoryEntry inside = Session(Day.AddDays(6), 23, 10);
        SessionHistoryEntry outside = Session(Day.AddDays(7), 0, 10);

        Assert.Equal([inside], HistoryCalendar.SessionsStartingBetween([inside, outside], Day, Day.AddDays(7), Berlin));
    }

    [Fact]
    public void AveragePeak_IsNullWithoutSessions()
    {
        Assert.Null(HistoryCalendar.AveragePeak([]));
        Assert.Equal(70.0, HistoryCalendar.AveragePeak([Session(Day, 1, 95), Session(Day, 8, 45)]));
    }

    private static SessionHistoryEntry Session(DateOnly day, int hour, double peak)
    {
        DateTime local = day.ToDateTime(new TimeOnly(hour, 0));
        var start = new DateTimeOffset(local, Berlin.GetUtcOffset(local));
        return new SessionHistoryEntry
        {
            StartsAt = start,
            ResetsAt = start.AddHours(5),
            IsCurrent = false,
            PeakPercent = peak,
            Usage = [],
        };
    }
}
