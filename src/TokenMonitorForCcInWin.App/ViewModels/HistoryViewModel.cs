using Microsoft.Data.Sqlite;
using TokenMonitorForCcInWin.App.Configuration;
using TokenMonitorForCcInWin.App.Localization;
using TokenMonitorForCcInWin.App.Mvvm;
using TokenMonitorForCcInWin.Core.Calculation;
using TokenMonitorForCcInWin.Core.Models;

namespace TokenMonitorForCcInWin.App.ViewModels;

/// <summary>
/// Week grid of past 5-hour sessions with key figures and a detail curve. Data is only loaded while the
/// page is visible.
/// </summary>
public sealed class HistoryViewModel : ObservableObject
{
    private const int DaysPerWeek = 7;

    // Default of the upper threshold in the original, used if all thresholds are switched off
    private const int DefaultLimitPercent = 95;

    private readonly Func<IReadOnlyList<SessionHistoryEntry>> _loadSessions;
    private readonly WidgetSettings _settings;
    private readonly DayOfWeek _firstDayOfWeek;
    private readonly TimeProvider _timeProvider;

    private IReadOnlyList<SessionHistoryEntry> _sessions = [];
    private int _weekOffset;
    // Selection by start time, so it survives a reload
    private DateTimeOffset? _selectedStart;
    private bool _isLoading;

    private bool _isVisible;
    private bool _isLoaded;
    private bool _hasLoadError;
    private bool _hasSessions;
    private string _weekText = string.Empty;
    private string _sessionCountText = string.Empty;
    private string _averagePeakText = string.Empty;
    private string _atLimitCountText = string.Empty;
    private string _atLimitLabel = string.Empty;
    private IReadOnlyList<HistoryDayRow> _days = [];
    private HistoryDetail? _detail;

    /// <summary>
    /// Creates the view model.
    /// </summary>
    /// <param name="loadSessions">Loads all recorded sessions, oldest first. Runs on a background thread.</param>
    /// <param name="settings">Source of the warning threshold.</param>
    /// <param name="firstDayOfWeek">First day of the week in the grid.</param>
    /// <param name="timeProvider">Clock and local time zone, system time by default.</param>
    public HistoryViewModel(
        Func<IReadOnlyList<SessionHistoryEntry>> loadSessions,
        WidgetSettings settings,
        DayOfWeek firstDayOfWeek,
        TimeProvider? timeProvider = null)
    {
        _loadSessions = loadSessions;
        _settings = settings;
        _firstDayOfWeek = firstDayOfWeek;
        _timeProvider = timeProvider ?? TimeProvider.System;

        ToggleCommand = new AsyncRelayCommand(ToggleAsync);
        PreviousWeekCommand = new RelayCommand(() => ChangeWeek(-1), HasOlderWeek);
        NextWeekCommand = new RelayCommand(() => ChangeWeek(1), () => _weekOffset < 0);
    }

    /// <summary>Opens or closes the page.</summary>
    public AsyncRelayCommand ToggleCommand { get; }

    /// <summary>Goes back one week, as long as older sessions exist.</summary>
    public RelayCommand PreviousWeekCommand { get; }

    /// <summary>Goes forward one week, up to the current one.</summary>
    public RelayCommand NextWeekCommand { get; }

    /// <summary>Whether the history is shown instead of the overview.</summary>
    public bool IsVisible
    {
        get => _isVisible;
        private set => SetProperty(ref _isVisible, value);
    }

    /// <summary>Whether data has been loaded at least once.</summary>
    public bool IsLoaded
    {
        get => _isLoaded;
        private set => SetProperty(ref _isLoaded, value);
    }

    /// <summary>Whether the last load failed.</summary>
    public bool HasLoadError
    {
        get => _hasLoadError;
        private set => SetProperty(ref _hasLoadError, value);
    }

    /// <summary>Whether sessions started in the shown week.</summary>
    public bool HasSessions
    {
        get => _hasSessions;
        private set => SetProperty(ref _hasSessions, value);
    }

    /// <summary>Date range of the shown week.</summary>
    public string WeekText
    {
        get => _weekText;
        private set => SetProperty(ref _weekText, value);
    }

    /// <summary>Number of sessions in the shown week.</summary>
    public string SessionCountText
    {
        get => _sessionCountText;
        private set => SetProperty(ref _sessionCountText, value);
    }

    /// <summary>Average peak usage of the shown week.</summary>
    public string AveragePeakText
    {
        get => _averagePeakText;
        private set => SetProperty(ref _averagePeakText, value);
    }

    /// <summary>Number of sessions that reached the warning threshold.</summary>
    public string AtLimitCountText
    {
        get => _atLimitCountText;
        private set => SetProperty(ref _atLimitCountText, value);
    }

    /// <summary>Label of the threshold tile, including the threshold itself.</summary>
    public string AtLimitLabel
    {
        get => _atLimitLabel;
        private set => SetProperty(ref _atLimitLabel, value);
    }

    /// <summary>The seven day rows of the shown week.</summary>
    public IReadOnlyList<HistoryDayRow> Days
    {
        get => _days;
        private set => SetProperty(ref _days, value);
    }

    /// <summary>Details of the selected session, or null without a selection.</summary>
    public HistoryDetail? Detail
    {
        get => _detail;
        private set
        {
            if (SetProperty(ref _detail, value))
            {
                OnPropertyChanged(nameof(HasDetail));
            }
        }
    }

    /// <summary>Whether a session is selected.</summary>
    public bool HasDetail => _detail is not null;

    private TimeZoneInfo TimeZone => _timeProvider.LocalTimeZone;

    // Counterpart of the original's upper warning threshold
    private int LimitPercent => _settings.NotificationThresholds.DefaultIfEmpty(DefaultLimitPercent).Max();

    /// <summary>
    /// Reloads the sessions if the page is open.
    /// </summary>
    public async Task ReloadIfVisibleAsync()
    {
        if (!IsVisible || _isLoading)
        {
            return;
        }

        _isLoading = true;
        try
        {
            _sessions = await Task.Run(_loadSessions).ConfigureAwait(true);
            HasLoadError = false;
            IsLoaded = true;
            Rebuild();
        }
        catch (SqliteException)
        {
            HasLoadError = true;
        }
        finally
        {
            _isLoading = false;
        }
    }

    /// <summary>
    /// Rebuilds all language-dependent texts after a language change.
    /// </summary>
    public void RefreshLocalizedTexts()
    {
        if (IsLoaded)
        {
            Rebuild();
        }
    }

    private Task ToggleAsync()
    {
        IsVisible = !IsVisible;
        _weekOffset = 0;
        _selectedStart = null;
        return ReloadIfVisibleAsync();
    }

    private void ChangeWeek(int step)
    {
        _selectedStart = null;
        _weekOffset += step;
        Rebuild();
    }

    private void ToggleSelection(SessionHistoryEntry session)
    {
        _selectedStart = _selectedStart == session.StartsAt ? null : session.StartsAt;
        ApplySelection();
    }

    private bool HasOlderWeek() =>
        _sessions.Count > 0 && HistoryCalendar.LocalDay(_sessions[0].StartsAt, TimeZone) < GetWeekStart();

    private DateOnly GetWeekStart()
    {
        DateOnly today = HistoryCalendar.LocalDay(_timeProvider.GetUtcNow(), TimeZone);
        return HistoryCalendar.StartOfWeek(today, _firstDayOfWeek).AddDays(_weekOffset * DaysPerWeek);
    }

    private bool IsAtLimit(SessionHistoryEntry session) => session.PeakPercent >= LimitPercent;

    /// <summary>
    /// Builds the shown week from the loaded sessions.
    /// </summary>
    private void Rebuild()
    {
        DateOnly weekStart = GetWeekStart();
        IReadOnlyList<SessionHistoryEntry> weekSessions = HistoryCalendar.SessionsStartingBetween(
            _sessions, weekStart, weekStart.AddDays(DaysPerWeek), TimeZone);

        HasSessions = weekSessions.Count > 0;
        WeekText = $"{HistoryFormatter.Date(weekStart)} – {HistoryFormatter.Date(weekStart.AddDays(DaysPerWeek - 1))}";
        SessionCountText = weekSessions.Count.ToString();
        AveragePeakText = HistoryCalendar.AveragePeak(weekSessions) is { } average
            ? HistoryFormatter.Percent(average)
            : Loc.T("Common.NoValue");
        AtLimitCountText = weekSessions.Count(IsAtLimit).ToString();
        AtLimitLabel = Loc.T("History.AtLimitCount", LimitPercent);
        Days = Enumerable.Range(0, DaysPerWeek).Select(i => BuildDay(weekStart.AddDays(i))).ToList();
        ApplySelection();

        PreviousWeekCommand.RaiseCanExecuteChanged();
        NextWeekCommand.RaiseCanExecuteChanged();
    }

    private HistoryDayRow BuildDay(DateOnly day) => new(
        HistoryFormatter.GridDay(day),
        HistoryCalendar.SegmentsForDay(_sessions, day, TimeZone)
            .Select(s => new HistoryBlockViewModel(s, IsAtLimit(s.Session), TimeZone, ToggleSelection))
            .ToList());

    private void ApplySelection()
    {
        foreach (HistoryBlockViewModel block in Days.SelectMany(d => d.Blocks))
        {
            block.IsSelected = block.Segment.Session.StartsAt == _selectedStart;
        }

        SessionHistoryEntry? selected = _sessions.FirstOrDefault(s => s.StartsAt == _selectedStart);
        Detail = selected is null ? null : BuildDetail(selected);
    }

    private HistoryDetail BuildDetail(SessionHistoryEntry session)
    {
        bool isAtLimit = IsAtLimit(session);
        return new HistoryDetail(
            HistoryFormatter.DayAndWindow(session, TimeZone),
            $"{HistoryFormatter.Peak(session, isAtLimit)} · {HistoryFormatter.WeeklyShort(session)}",
            new ChartSeries { ElapsedRatio = 0, Usage = session.Usage, Projection = [] },
            isAtLimit ? ChartSeverity.Critical : ChartSeverity.Normal,
            HistoryFormatter.Time(session.StartsAt, TimeZone),
            HistoryFormatter.Time(session.ResetsAt, TimeZone));
    }
}
