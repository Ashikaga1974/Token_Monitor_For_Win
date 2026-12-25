using Microsoft.Data.Sqlite;
using TokenMonitorForCcInWin.App.Configuration;
using TokenMonitorForCcInWin.App.ViewModels;
using TokenMonitorForCcInWin.Core.Models;
using Xunit;

namespace TokenMonitorForCcInWin.Tests;

/// <summary>
/// Tests for week navigation, key figures and selection of the history page.
/// </summary>
public class HistoryViewModelTests
{
    // Friday noon; the week starts on Monday, 2026-12-21
    private static readonly DateTimeOffset Now = new(2026, 12, 25, 12, 0, 0, TimeSpan.Zero);

    private readonly WidgetSettings _settings = new();
    private Func<IReadOnlyList<SessionHistoryEntry>> _load = () =>
        [Session(-8, 100), Session(-2, 95), Session(-1, 45)];

    [Fact]
    public async Task Reload_WhileClosed_DoesNotLoad()
    {
        _load = () => throw new InvalidOperationException("must not be called");
        HistoryViewModel history = Create();

        await history.ReloadIfVisibleAsync();

        Assert.False(history.IsLoaded);
    }

    [Fact]
    public async Task Open_ShowsKeyFiguresOfCurrentWeek()
    {
        HistoryViewModel history = await OpenAsync();

        Assert.Equal(7, history.Days.Count);
        Assert.Equal("2", history.SessionCountText);
        Assert.Equal("70%", history.AveragePeakText);
        Assert.Equal("1", history.AtLimitCountText);
        Assert.False(history.NextWeekCommand.CanExecute(null));
    }

    [Fact]
    public async Task PreviousWeek_StopsAtOldestSession()
    {
        HistoryViewModel history = await OpenAsync();

        Assert.True(history.PreviousWeekCommand.CanExecute(null));
        history.PreviousWeekCommand.Execute(null);

        Assert.Equal("1", history.SessionCountText);
        Assert.False(history.PreviousWeekCommand.CanExecute(null));
        Assert.True(history.NextWeekCommand.CanExecute(null));
    }

    [Fact]
    public async Task Selection_SurvivesReloadAndEndsWithWeekChange()
    {
        HistoryViewModel history = await OpenAsync();
        Blocks(history).First().SelectCommand.Execute(null);

        await history.ReloadIfVisibleAsync();

        Assert.True(history.HasDetail);
        Assert.Equal(ChartSeverity.Critical, history.Detail!.Severity);
        Assert.True(Blocks(history).First().IsSelected);

        history.PreviousWeekCommand.Execute(null);
        Assert.False(history.HasDetail);
    }

    [Fact]
    public async Task Select_Twice_ClearsSelection()
    {
        HistoryViewModel history = await OpenAsync();
        HistoryBlockViewModel block = Blocks(history).First();

        block.SelectCommand.Execute(null);
        block.SelectCommand.Execute(null);

        Assert.False(history.HasDetail);
        Assert.False(block.IsSelected);
    }

    [Theory]
    [InlineData(new[] { 40, 80 }, "1")]
    [InlineData(new[] { 40 }, "2")]
    [InlineData(new int[0], "1")] // no thresholds: 95 % as in the original
    public async Task AtLimit_UsesHighestThreshold(int[] thresholds, string expected)
    {
        _settings.NotificationThresholds = [.. thresholds];

        Assert.Equal(expected, (await OpenAsync()).AtLimitCountText);
    }

    [Fact]
    public async Task DatabaseError_ShowsErrorAndKeepsLoadedData()
    {
        HistoryViewModel history = await OpenAsync();
        _load = () => throw new SqliteException("locked", 5);

        await history.ReloadIfVisibleAsync();

        Assert.True(history.HasLoadError);
        Assert.Equal("2", history.SessionCountText);
    }

    private static IEnumerable<HistoryBlockViewModel> Blocks(HistoryViewModel history) =>
        history.Days.SelectMany(d => d.Blocks);

    private HistoryViewModel Create() =>
        new(() => _load(), _settings, DayOfWeek.Monday, new UtcTimeProvider());

    private async Task<HistoryViewModel> OpenAsync()
    {
        HistoryViewModel history = Create();
        history.ToggleCommand.Execute(null);
        // The command cannot be awaited; it becomes executable again when loading is done
        Assert.True(await Task.Run(() => SpinWait.SpinUntil(
            () => history.ToggleCommand.CanExecute(null), TimeSpan.FromSeconds(5))));
        return history;
    }

    private static SessionHistoryEntry Session(int dayOffset, double peak) => new()
    {
        StartsAt = Now.AddDays(dayOffset),
        ResetsAt = Now.AddDays(dayOffset).AddHours(5),
        IsCurrent = false,
        PeakPercent = peak,
        Usage = [],
    };

    /// <summary>
    /// Fixed time in UTC, so the tests do not depend on the time zone of the machine.
    /// </summary>
    private sealed class UtcTimeProvider : TimeProvider
    {
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
