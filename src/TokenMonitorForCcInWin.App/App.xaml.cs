using System.ComponentModel;
using System.Globalization;
using System.Net.Http;
using System.Windows;
using TokenMonitorForCcInWin.App.Configuration;
using TokenMonitorForCcInWin.App.Localization;
using TokenMonitorForCcInWin.App.Theming;
using TokenMonitorForCcInWin.App.ViewModels;
using TokenMonitorForCcInWin.Core;
using TokenMonitorForCcInWin.Core.Api;
using TokenMonitorForCcInWin.Core.Configuration;
using TokenMonitorForCcInWin.Core.Notifications;
using TokenMonitorForCcInWin.Core.Process;
using TokenMonitorForCcInWin.Core.Storage;

namespace TokenMonitorForCcInWin.App;

/// <summary>
/// Application entry point. Wires up dependencies by hand (composition root)
/// and shows the widget window along with the tray icon.
/// </summary>
public partial class App : Application
{
    private HttpClient? _httpClient;
    private TrayIcon? _trayIcon;
    private MainViewModel? _viewModel;
    private MainWindow? _window;
    private WidgetSettings? _settings;
    private WidgetSettingsStore? _settingsStore;
    private AutostartManager? _autostartManager;
    private SettingsWindow? _settingsWindow;
    private AboutWindow? _aboutWindow;

    /// <summary>
    /// Builds the object graph and opens the widget.
    /// </summary>
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // The app keeps running in the tray even when the widget window is hidden
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        // Carry over the history DB and settings from the AppData folder used before the rename
        AppDataMigration.MigrateLegacyAppData("TokenMonitor", ["history.db", "widget-settings.json"]);

        _httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        _settingsStore = new WidgetSettingsStore();
        _settings = _settingsStore.Load();

        // Read before the language is applied: that replaces CurrentCulture and with it the regional setting
        DayOfWeek firstDayOfWeek = CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek;

        // Load language catalogs before creating view models/windows so {loc:T} bindings resolve right away
        LocalizationManager.Instance.Initialize(_settings.Language);

        // Normalize mutually exclusive options (e.g. from an old saved state).
        if (_settings.Topmost && _settings.AutoHide)
        {
            _settings.AutoHide = false;
        }

        // Load the color scheme before creating windows (DynamicResource bindings)
        ThemeManager.Initialize(_settings.Theme);

        var rateLimiter = new RateLimiter();
        var usageClient = new AnthropicUsageClient(_httpClient, rateLimiter);
        var store = new SqliteSnapshotStore();
        var processDetector = new WmiClaudeProcessDetector();
        var statsService = new StatsService(store, usageClient, processDetector);
        // The DB holds at most 60 days of snapshots, so this takes milliseconds and can run synchronously
        statsService.CompactHistory();
        var notificationEvaluator = new NotificationThresholdEvaluator();

        _viewModel = new MainViewModel(statsService, _settings, notificationEvaluator, firstDayOfWeek);
        _window = new MainWindow(_viewModel, _settings, _settingsStore, ToggleSettings, SetAutoHide, ShowAbout);
        _window.Show();

        _autostartManager = new AutostartManager(new RunKeyAutostartRegistry());
        // Clean up the autostart entry from before the rename (value name "TokenMonitor")
        _autostartManager.MigrateLegacyEntry("TokenMonitor");
        var trayActions = new TrayMenuActions(
            OnShow: ShowWindow,
            OnShowSettings: ShowSettings,
            OnExit: Shutdown);
        _trayIcon = new TrayIcon(trayActions);
        UpdateTrayIcon();
        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        // Usage changes (session/week) should also update the tooltip
        _viewModel.Session.PropertyChanged += OnLimitPropertyChanged;
        _viewModel.Weekly.PropertyChanged += OnLimitPropertyChanged;
        _viewModel.NotificationRaised += OnNotificationRaised;
        // The tray tooltip is computed text and does not update by itself when the language changes
        LocalizationManager.Instance.CultureChanged += OnCultureChanged;
    }

    /// <summary>Updates the tray tooltip after the language is changed at runtime.</summary>
    private void OnCultureChanged(object? sender, EventArgs e) => UpdateTrayIcon();

    /// <summary>
    /// Gear button in the widget: opens the settings dialog, or closes it if it is already open.
    /// The tray menu still uses <see cref="ShowSettings"/> (open only).
    /// </summary>
    private void ToggleSettings()
    {
        if (_settingsWindow is not null)
        {
            _settingsWindow.Close();
            return;
        }

        ShowSettings();
    }

    /// <summary>
    /// Opens the settings dialog next to the widget window. If it is already open, it is only brought
    /// to the front (no second instance).
    /// </summary>
    private void ShowSettings()
    {
        if (_settings is null || _settingsStore is null || _window is null
            || _viewModel is null || _autostartManager is null)
        {
            return;
        }

        // If the widget is hidden at the screen edge, reveal it first. Otherwise the dialog would show up
        // next to the narrow tab at the screen edge (the wrong place). The dialog follows the
        // reveal animation through the LocationChanged subscription and ends up in the right position.
        _window.Show();
        _window.SetAutoHideSuspended(true);

        if (_settingsWindow is not null)
        {
            _settingsWindow.Activate();
            return;
        }

        var actions = new SettingsActions(
            GetAutostart: _autostartManager.IsEnabled,
            SetAutostart: enabled => TrySetAutostart(_autostartManager, enabled),
            SetTheme: SetThemePreference,
            SetLanguage: SetLanguagePreference,
            SetTopmost: SetWindowTopmost,
            SetAutoHide: SetAutoHide,
            SetDisplayMonitor: SetDisplayMonitor,
            ApplyOpacity: ApplyOpacity,
            ApplyUpdateInterval: () => _viewModel.ApplyUpdateInterval(),
            SetNotificationsEnabled: SetNotificationsEnabled,
            SetThresholdActive: SetThresholdActive,
            ResetAll: ResetSettings);

        var viewModel = new SettingsViewModel(_settings, _settingsStore, actions);
        _settingsWindow = new SettingsWindow(viewModel, _window);
        _settingsWindow.Closed += (_, _) =>
        {
            _settingsWindow = null;
            _window?.SetAutoHideSuspended(false);
        };
        _settingsWindow.Show();
        _settingsWindow.Activate();
    }

    /// <summary>
    /// Opens the About dialog next to the widget. If it is already open, it is only brought to the front.
    /// </summary>
    private void ShowAbout()
    {
        if (_window is null)
        {
            return;
        }

        // Der About-Dialog bleibt auf verwalteten Hosts verborgen; nur unverwaltete Installationen öffnen ihn.
        if (RuntimeEnvironment.IsManagedHost())
        {
            return;
        }

        // Same as for settings: reveal a widget hidden at the screen edge first and keep it revealed
        _window.Show();
        _window.SetAutoHideSuspended(true);

        if (_aboutWindow is not null)
        {
            _aboutWindow.Activate();
            return;
        }

        _aboutWindow = new AboutWindow(new AboutViewModel(), _window);
        _aboutWindow.Closed += (_, _) =>
        {
            _aboutWindow = null;
            _window?.SetAutoHideSuspended(false);
        };
        _aboutWindow.Show();
        _aboutWindow.Activate();
    }

    /// <summary>Applies the opacity to the running window (clamped to the valid range).</summary>
    private void ApplyOpacity(double opacity)
    {
        if (_window is not null)
        {
            _window.Opacity = Math.Clamp(opacity, 0.3, 1.0);
        }
    }

    /// <summary>
    /// Sets autostart and shows a message on failure (e.g. a locked Run key)
    /// instead of letting the tray click crash the application.
    /// </summary>
    private static void TrySetAutostart(AutostartManager manager, bool enabled)
    {
        try
        {
            manager.SetEnabled(enabled);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or InvalidOperationException)
        {
            MessageBox.Show(
                Loc.T("Dialog.Autostart.Failed", ex.Message),
                Loc.T("App.Title"),
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    /// <summary>
    /// Toggles whether the widget window stays on top, saves the setting
    /// and applies it to the running window right away.
    /// </summary>
    private void SetWindowTopmost(bool enabled)
    {
        if (_settings is null || _settingsStore is null)
        {
            return;
        }

        _settings.Topmost = enabled;

        // "Always on top" and "Auto-hide at screen edge" are mutually exclusive.
        if (enabled && _settings.AutoHide)
        {
            _settings.AutoHide = false;
            _window?.ApplyAutoHide(false);
            _window?.SyncPinState();
        }

        _settingsStore.Save(_settings);

        if (_window is not null)
        {
            _window.Topmost = enabled;
        }
    }

    /// <summary>
    /// Toggles whether the widget window auto-hides at the screen edge, saves the
    /// setting and applies it to the running window right away.
    /// </summary>
    private void SetAutoHide(bool enabled)
    {
        if (_settings is null || _settingsStore is null)
        {
            return;
        }

        _settings.AutoHide = enabled;

        // "Auto-hide at screen edge" and "Always on top" are mutually exclusive.
        if (enabled && _settings.Topmost)
        {
            _settings.Topmost = false;
            if (_window is not null)
            {
                _window.Topmost = false;
            }
        }

        _settingsStore.Save(_settings);

        _window?.ApplyAutoHide(enabled);
        // Keep the pin button in sync, whether the change came from the pin itself or from the dialog
        _window?.SyncPinState();
        // Update an open settings dialog in case the change came from the pin in the widget
        (_settingsWindow?.DataContext as SettingsViewModel)?.RefreshWindowStates();
    }

    /// <summary>
    /// Sets the monitor the widget is placed on (null = primary), saves it and moves the running window there.
    /// </summary>
    private void SetDisplayMonitor(string? deviceName)
    {
        if (_settings is null || _settingsStore is null)
        {
            return;
        }

        _settings.DisplayMonitor = deviceName;
        _settingsStore.Save(_settings);

        _window?.ApplyDisplayMonitor();
    }

    /// <summary>
    /// Takes the selected theme setting, saves it and applies the scheme right away.
    /// </summary>
    private void SetThemePreference(ThemePreference preference)
    {
        if (_settings is null || _settingsStore is null)
        {
            return;
        }

        _settings.Theme = preference;
        _settingsStore.Save(_settings);
        ThemeManager.SetPreference(preference);
    }

    /// <summary>
    /// Takes the selected language (culture code), applies it right away and saves it. Bound texts
    /// update through the indexer notification, computed texts through CultureChanged.
    /// </summary>
    private void SetLanguagePreference(string culture)
    {
        if (_settings is null || _settingsStore is null)
        {
            return;
        }

        LocalizationManager.Instance.SetCulture(culture);
        _settings.Language = culture;
        _settingsStore.Save(_settings);
    }

    /// <summary>
    /// After asking for confirmation, resets all settings and the window position to the factory
    /// defaults and applies them to the running widget right away.
    /// </summary>
    private void ResetSettings()
    {
        if (_settings is null || _settingsStore is null || _window is null)
        {
            return;
        }

        MessageBoxResult answer = MessageBox.Show(
            Loc.T("Dialog.Reset.Message"),
            Loc.T("App.Title"),
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (answer != MessageBoxResult.Yes)
        {
            return;
        }

        _settings.ResetToDefaults();
        _settingsStore.Save(_settings);

        ThemeManager.SetPreference(_settings.Theme);
        _window.ResetToDefaults();
        _window.Show();
        _window.Activate();
    }

    /// <summary>
    /// Toggles threshold notifications and saves the setting.
    /// </summary>
    private void SetNotificationsEnabled(bool enabled)
    {
        if (_settings is null || _settingsStore is null)
        {
            return;
        }

        _settings.NotificationsEnabled = enabled;
        _settingsStore.Save(_settings);
    }

    /// <summary>
    /// Adds or removes a notification threshold and saves the setting.
    /// </summary>
    private void SetThresholdActive(int threshold, bool active)
    {
        if (_settings is null || _settingsStore is null)
        {
            return;
        }

        if (active && !_settings.NotificationThresholds.Contains(threshold))
        {
            _settings.NotificationThresholds.Add(threshold);
        }
        else if (!active)
        {
            _settings.NotificationThresholds.Remove(threshold);
        }

        _settings.NotificationThresholds.Sort();
        _settingsStore.Save(_settings);
    }

    /// <summary>
    /// Shows a crossed utilization threshold as a tray balloon.
    /// </summary>
    private void OnNotificationRaised(object? sender, NotificationEvent e) =>
        _trayIcon?.ShowBalloon(
            Loc.T("App.Title"),
            Loc.T("Notification.ThresholdReached", e.LimitLabel, e.Utilization, e.Threshold));

    /// <summary>
    /// Keeps the tray icon in sync with the number of active instances.
    /// </summary>
    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.ActiveSessionCount))
        {
            UpdateTrayIcon();
        }
    }

    /// <summary>
    /// Keeps the tray tooltip in sync with the current session and weekly usage.
    /// </summary>
    private void OnLimitPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(LimitViewModel.PercentText))
        {
            UpdateTrayIcon();
        }
    }

    /// <summary>
    /// Passes the instance count and current usage (session/week) to the tray icon.
    /// </summary>
    private void UpdateTrayIcon()
    {
        if (_viewModel is null)
        {
            return;
        }

        _trayIcon?.Update(
            _viewModel.ActiveSessionCount,
            _viewModel.Session.PercentText,
            _viewModel.Weekly.PercentText);
    }

    /// <summary>
    /// Brings the widget window to the front (from the tray).
    /// </summary>
    private void ShowWindow()
    {
        if (_window is null)
        {
            return;
        }

        _window.Show();
        _window.RevealFromAutoHide();
        _window.Activate();
    }

    /// <summary>
    /// Disposes the tray icon and HttpClient on exit.
    /// </summary>
    protected override void OnExit(ExitEventArgs e)
    {
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
            _viewModel.NotificationRaised -= OnNotificationRaised;
        }

        LocalizationManager.Instance.CultureChanged -= OnCultureChanged;

        ThemeManager.Shutdown();
        _trayIcon?.Dispose();
        _httpClient?.Dispose();
        base.OnExit(e);
    }
}
