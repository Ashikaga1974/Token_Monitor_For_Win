using System.Globalization;
using System.IO;
using System.Windows.Threading;
using TokenMonitorForCcInWin.App.Configuration;
using TokenMonitorForCcInWin.App.Localization;
using TokenMonitorForCcInWin.App.Mvvm;
using TokenMonitorForCcInWin.Core;
using TokenMonitorForCcInWin.Core.Api;
using TokenMonitorForCcInWin.Core.Calculation;
using TokenMonitorForCcInWin.Core.Models;
using TokenMonitorForCcInWin.Core.Notifications;

namespace TokenMonitorForCcInWin.App.ViewModels;

/// <summary>
/// Main view model of the desktop widget. Controls the periodic refresh and the display.
/// </summary>
public sealed class MainViewModel : ObservableObject
{
    private readonly StatsService _statsService;
    private readonly WidgetSettings _settings;
    private readonly NotificationThresholdEvaluator _notificationEvaluator;
    private readonly DispatcherTimer _timer;

    // Status line as a factory instead of finished text, so it can be rebuilt on a language change
    private Func<string> _statusSource = () => Loc.T("Status.Starting");
    private string _statusText = Loc.T("Status.Starting");
    private UsageStats? _lastStats;
    private string _modelName = string.Empty;
    private string _lastUpdatedText = string.Empty;
    private bool _isActive;
    private int _activeSessionCount;
    private string _activeSessionText = string.Empty;

    /// <summary>
    /// Creates the view model and sets up the refresh timer.
    /// </summary>
    public MainViewModel(
        StatsService statsService,
        WidgetSettings settings,
        NotificationThresholdEvaluator notificationEvaluator,
        DayOfWeek firstDayOfWeek)
    {
        _statsService = statsService;
        _settings = settings;
        _notificationEvaluator = notificationEvaluator;

        Session = new LimitViewModel("Limit.Session.Title", fixedSeparatorCount: 5);
        Weekly = new LimitViewModel("Limit.Weekly.Title", supportsTimeframes: true);
        History = new HistoryViewModel(statsService.GetSessionHistory, settings, firstDayOfWeek);
        RefreshCommand = new AsyncRelayCommand(() => RefreshAsync(force: true));

        _timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(Math.Clamp(settings.UpdateIntervalSeconds, 15, 300)),
        };
        _timer.Tick += async (_, _) => await RefreshAsync(force: false).ConfigureAwait(true);

        // Re-render computed texts (status, last updated, instances, limits) on a language change. The
        // {loc:T} bindings update themselves, these texts do not.
        LocalizationManager.Instance.CultureChanged += OnCultureChanged;
    }

    /// <summary>Rebuilds language-dependent computed texts after a language change at runtime.</summary>
    private void OnCultureChanged(object? sender, EventArgs e)
    {
        // Save the status source first: ApplyDisplay resets it, but a later error status (e.g. rate limit)
        // must be kept.
        Func<string> status = _statusSource;

        Session.RefreshLocalizedTexts();
        Weekly.RefreshLocalizedTexts();
        History.RefreshLocalizedTexts();

        if (_lastStats is not null)
        {
            ApplyDisplay(_lastStats);
        }

        SetStatus(status);
    }

    /// <summary>Sets the status line from a factory that is evaluated again on language changes.</summary>
    private void SetStatus(Func<string> source)
    {
        _statusSource = source;
        StatusText = source();
    }

    /// <summary>
    /// Metrics of the session limit.
    /// </summary>
    public LimitViewModel Session { get; }

    /// <summary>
    /// Metrics of the weekly limit.
    /// </summary>
    public LimitViewModel Weekly { get; }

    /// <summary>
    /// Session history, shown instead of the overview.
    /// </summary>
    public HistoryViewModel History { get; }

    /// <summary>
    /// Command for a manual, forced refresh.
    /// </summary>
    public AsyncRelayCommand RefreshCommand { get; }

    /// <summary>
    /// Raised when a usage threshold has been newly crossed.
    /// </summary>
    public event EventHandler<NotificationEvent>? NotificationRaised;

    /// <summary>
    /// Display version of the app (from the assembly, format "v1.0.0") for the header.
    /// </summary>
    public string AppVersion => AppInfo.Version;

    /// <summary>
    /// Status line (active/inactive, rate limit, error).
    /// </summary>
    public string StatusText
    {
        get => _statusText;
        private set => SetProperty(ref _statusText, value);
    }

    /// <summary>
    /// Display name of the model currently in use.
    /// </summary>
    public string ModelName
    {
        get => _modelName;
        private set => SetProperty(ref _modelName, value);
    }

    /// <summary>
    /// Time of the last refresh as text.
    /// </summary>
    public string LastUpdatedText
    {
        get => _lastUpdatedText;
        private set => SetProperty(ref _lastUpdatedText, value);
    }

    /// <summary>
    /// Whether an active Claude Code session is currently detected.
    /// </summary>
    public bool IsActive
    {
        get => _isActive;
        private set => SetProperty(ref _isActive, value);
    }

    /// <summary>
    /// Number of active Claude instances (for the tray icon).
    /// </summary>
    public int ActiveSessionCount
    {
        get => _activeSessionCount;
        private set => SetProperty(ref _activeSessionCount, value);
    }

    /// <summary>
    /// Number of active Claude instances as text (e.g. "2 instances"), empty if there are none.
    /// </summary>
    public string ActiveSessionText
    {
        get => _activeSessionText;
        private set => SetProperty(ref _activeSessionText, value);
    }

    /// <summary>
    /// Starts the initial refresh and the periodic timer.
    /// </summary>
    public async Task StartAsync()
    {
        await RefreshAsync(force: true).ConfigureAwait(true);
        _timer.Start();
    }

    /// <summary>
    /// Stops the timer (when the window closes).
    /// </summary>
    public void Stop() => _timer.Stop();

    /// <summary>Applies a changed refresh interval to the running timer right away.</summary>
    public void ApplyUpdateInterval()
    {
        _timer.Interval = TimeSpan.FromSeconds(Math.Clamp(_settings.UpdateIntervalSeconds, 15, 300));
    }

    /// <summary>
    /// Runs an evaluation and updates the display. WMI and SQLite access runs
    /// on a background thread so the UI does not block.
    /// </summary>
    private async Task RefreshAsync(bool force)
    {
        try
        {
            UsageStats stats = await Task.Run(() => _statsService.RefreshAndComputeAsync(force)).ConfigureAwait(true);
            ApplyStats(stats);
            await History.ReloadIfVisibleAsync().ConfigureAwait(true);
        }
        catch (FileNotFoundException)
        {
            SetStatus(() => Loc.T("Status.NoToken"));
        }
        catch (InvalidOperationException)
        {
            SetStatus(() => Loc.T("Status.InvalidToken"));
        }
        catch (RateLimitedException ex)
        {
            int remaining = ex.RemainingSeconds;
            SetStatus(() => Loc.T("Status.RateLimit", remaining));
        }
    }

    /// <summary>
    /// Copies an evaluation result into the display properties.
    /// </summary>
    private void ApplyStats(UsageStats stats)
    {
        if (stats.Error is not null)
        {
            string error = stats.Error;
            SetStatus(() => error);
            return;
        }

        _lastStats = stats;
        ApplyDisplay(stats);
        RaiseThresholdNotifications(stats);
    }

    /// <summary>
    /// Copies the display values of a result (without notifications). Also called again with the
    /// last result after a language change.
    /// </summary>
    private void ApplyDisplay(UsageStats stats)
    {
        IsActive = stats.IsActive;
        ActiveSessionCount = stats.ActiveSessionCount;
        ActiveSessionText = FormatSessionCount(stats.ActiveSessionCount);
        ModelName = ModelUsageAggregator.FormatBadge(stats.Models, stats.Model);
        Session.Update(stats.Session);
        Weekly.Update(stats.Weekly);

        SetStatus(stats switch
        {
            { IsRateLimited: true } => () => Loc.T("Status.RateLimit", stats.RateLimitRemainingSeconds),
            { IsActive: true } => () => Loc.T("Status.Active"),
            _ => () => Loc.T("Status.Inactive"),
        });
        LastUpdatedText = Loc.T("Status.LastUpdated",
            stats.Timestamp.ToLocalTime().LocalDateTime.ToString("HH:mm:ss", CultureInfo.CurrentCulture));
    }

    /// <summary>
    /// Checks the new metrics against the configured thresholds and reports crossings.
    /// </summary>
    private void RaiseThresholdNotifications(UsageStats stats)
    {
        if (!_settings.NotificationsEnabled || _settings.NotificationThresholds.Count == 0)
        {
            return;
        }

        foreach (NotificationEvent notification in _notificationEvaluator.Evaluate(
            stats, _settings.NotificationThresholds,
            Loc.T("Limit.Session.Title"), Loc.T("Limit.Weekly.Title"), Loc.T("Limit.WeeklySonnet.Title")))
        {
            NotificationRaised?.Invoke(this, notification);
        }
    }

    /// <summary>
    /// Formats the number of active instances (empty for 0, singular/plural from 1 on).
    /// </summary>
    private static string FormatSessionCount(int count) => count switch
    {
        <= 0 => string.Empty,
        1 => Loc.T("Sessions.One"),
        _ => Loc.T("Sessions.Many", count),
    };
}
