using System.Collections.ObjectModel;
using System.Windows.Input;
using TokenMonitorForCcInWin.App.Configuration;
using TokenMonitorForCcInWin.App.Localization;
using TokenMonitorForCcInWin.App.Mvvm;
using TokenMonitorForCcInWin.App.Theming;
using TokenMonitorForCcInWin.Core.Localization;

namespace TokenMonitorForCcInWin.App.ViewModels;

/// <summary>
/// A selectable theme option for the list in the settings dialog. The label is resolved via the
/// translation key so it follows a language change while the dialog is open.
/// </summary>
public sealed class ThemeOption(string labelKey, ThemePreference value) : ObservableObject
{
    /// <summary>Label in the active language.</summary>
    public string Label => Loc.T(labelKey);

    /// <summary>The matching theme value.</summary>
    public ThemePreference Value { get; } = value;

    /// <summary>Raises a change notification for the label after a language switch.</summary>
    public void RefreshLabel() => OnPropertyChanged(nameof(Label));
}

/// <summary>
/// A selectable monitor for the list in the settings dialog. The primary-monitor entry uses an empty device
/// name instead of null, since a WPF ComboBox does not reliably match a null SelectedValue.
/// </summary>
public sealed class MonitorOption(int number, string deviceName, int width, int height) : ObservableObject
{
    /// <summary>Label in the active language ("Primary monitor" or "Monitor n (w×h)").</summary>
    public string Label => string.IsNullOrEmpty(DeviceName)
        ? Loc.T("Monitor.Primary")
        : Loc.T("Monitor.Format", number, width, height);

    /// <summary>Device name of the monitor; empty = primary monitor.</summary>
    public string DeviceName { get; } = deviceName;

    /// <summary>Raises a change notification for the label after a language switch.</summary>
    public void RefreshLabel() => OnPropertyChanged(nameof(Label));
}

/// <summary>
/// Logic of the settings dialog. Applies every change right away (consistent with the former tray behavior):
/// simple values are written to the settings and saved directly, stateful options go through
/// <see cref="SettingsActions"/> so the app's normalization logic
/// (mutual exclusion, autostart, theme, notifications) is reused.
/// </summary>
public sealed class SettingsViewModel : ObservableObject
{
    // Thresholds (percent) selectable in the dialog, same as in the former tray submenu.
    private static readonly int[] AvailableThresholds = [50, 75, 80, 90, 95];

    private readonly WidgetSettings _settings;
    private readonly WidgetSettingsStore _settingsStore;
    private readonly SettingsActions _actions;

    // Suppresses writing back and applying while the properties are loaded from the settings.
    private bool _loading;

    /// <summary>Creates the view model and loads the current values from the settings.</summary>
    public SettingsViewModel(WidgetSettings settings, WidgetSettingsStore settingsStore, SettingsActions actions)
    {
        _settings = settings;
        _settingsStore = settingsStore;
        _actions = actions;

        Thresholds = [.. AvailableThresholds.Select(p => new ThresholdOption(p, _actions.SetThresholdActive))];
        ResetCommand = new RelayCommand(Reset);

        LoadFromSettings();

        // Computed labels (theme, thresholds, completeness) follow a language change
        LocalizationManager.Instance.CultureChanged += OnCultureChanged;
    }

    /// <summary>The selectable color scheme options (System follows Windows).</summary>
    public IReadOnlyList<ThemeOption> ThemeOptions { get; } =
    [
        new("Theme.System", ThemePreference.System),
        new("Theme.Light", ThemePreference.Light),
        new("Theme.Dark", ThemePreference.Dark),
    ];

    /// <summary>The available UI languages (built-in and custom) for the selection.</summary>
    public ObservableCollection<LanguageInfo> LanguageOptions { get; } = [];

    private string _languageCompleteness = string.Empty;

    /// <summary>Readable completeness of the selected language (e.g. "87% translated").</summary>
    public string LanguageCompleteness
    {
        get => _languageCompleteness;
        private set => SetProperty(ref _languageCompleteness, value);
    }

    /// <summary>The notification thresholds that can be checked.</summary>
    public IReadOnlyList<ThresholdOption> Thresholds { get; }

    private ThemePreference _selectedTheme;

    /// <summary>Selected color scheme.</summary>
    public ThemePreference SelectedTheme
    {
        get => _selectedTheme;
        set
        {
            if (SetProperty(ref _selectedTheme, value) && !_loading)
            {
                _actions.SetTheme(value);
            }
        }
    }

    private string _selectedLanguage = string.Empty;

    /// <summary>
    /// Selected UI language (BCP 47 language code). The change takes effect right away via the
    /// <see cref="LocalizationManager"/>, without a restart.
    /// </summary>
    public string SelectedLanguage
    {
        get => _selectedLanguage;
        set
        {
            if (SetProperty(ref _selectedLanguage, value) && !_loading && !string.IsNullOrEmpty(value))
            {
                _actions.SetLanguage(value);
                UpdateLanguageCompleteness();
            }
        }
    }

    private bool _autostart;

    /// <summary>Whether the app starts with Windows.</summary>
    public bool Autostart
    {
        get => _autostart;
        set
        {
            if (SetProperty(ref _autostart, value) && !_loading)
            {
                _actions.SetAutostart(value);
                // Read back the actual state (SetAutostart can fail on an error).
                _loading = true;
                Autostart = _actions.GetAutostart();
                _loading = false;
            }
        }
    }

    private bool _topmost;

    /// <summary>Whether the window always stays on top. Mutually exclusive with <see cref="AutoHide"/>.</summary>
    public bool Topmost
    {
        get => _topmost;
        set
        {
            if (SetProperty(ref _topmost, value) && !_loading)
            {
                _actions.SetTopmost(value);
                ReloadMutualExclusive();
            }
        }
    }

    private bool _autoHide;

    /// <summary>Whether the window hides at the right edge. Mutually exclusive with <see cref="Topmost"/>.</summary>
    public bool AutoHide
    {
        get => _autoHide;
        set
        {
            if (SetProperty(ref _autoHide, value) && !_loading)
            {
                _actions.SetAutoHide(value);
                ReloadMutualExclusive();
            }
        }
    }

    /// <summary>
    /// The selectable monitors: "primary monitor" plus every connected monitor. Determined when the dialog
    /// opens, so a newly connected monitor shows up on the next open.
    /// </summary>
    public IReadOnlyList<MonitorOption> DisplayMonitorOptions { get; } =
    [
        new(0, string.Empty, 0, 0),
        .. HomeMonitor.GetMonitors().Select((m, i) => new MonitorOption(i + 1, m.DeviceName, m.Width, m.Height)),
    ];

    private string _selectedDisplayMonitor = string.Empty;

    /// <summary>Device name of the chosen monitor; empty = primary monitor (stored as null).</summary>
    public string SelectedDisplayMonitor
    {
        get => _selectedDisplayMonitor;
        set
        {
            if (SetProperty(ref _selectedDisplayMonitor, value ?? string.Empty) && !_loading)
            {
                _actions.SetDisplayMonitor(string.IsNullOrEmpty(value) ? null : value);
            }
        }
    }

    private int _updateIntervalSeconds;

    /// <summary>Interval (seconds) at which the stats are fetched again.</summary>
    public int UpdateIntervalSeconds
    {
        get => _updateIntervalSeconds;
        set
        {
            if (SetProperty(ref _updateIntervalSeconds, value) && !_loading)
            {
                _settings.UpdateIntervalSeconds = value;
                _settingsStore.Save(_settings);
                _actions.ApplyUpdateInterval();
            }
        }
    }

    private double _opacity;

    /// <summary>Window opacity (0.3 to 1.0).</summary>
    public double Opacity
    {
        get => _opacity;
        set
        {
            double clamped = Math.Clamp(value, 0.3, 1.0);
            if (SetProperty(ref _opacity, clamped) && !_loading)
            {
                _settings.Opacity = clamped;
                _settingsStore.Save(_settings);
                _actions.ApplyOpacity(clamped);
            }
        }
    }

    private bool _notificationsEnabled;

    /// <summary>Whether threshold notifications (tray balloon) are shown.</summary>
    public bool NotificationsEnabled
    {
        get => _notificationsEnabled;
        set
        {
            if (SetProperty(ref _notificationsEnabled, value) && !_loading)
            {
                _actions.SetNotificationsEnabled(value);
            }
        }
    }

    /// <summary>Resets all settings to defaults (the app asks for confirmation).</summary>
    public ICommand ResetCommand { get; }

    /// <summary>
    /// Loads all values from the settings into the properties without triggering apply callbacks.
    /// Used initially and after a reset so the dialog shows the real state.
    /// </summary>
    public void LoadFromSettings()
    {
        _loading = true;

        SelectedTheme = _settings.Theme;
        LoadLanguages();
        Autostart = _actions.GetAutostart();
        Topmost = _settings.Topmost;
        AutoHide = _settings.AutoHide;
        SelectedDisplayMonitor = _settings.DisplayMonitor ?? string.Empty;
        UpdateIntervalSeconds = _settings.UpdateIntervalSeconds;
        Opacity = _settings.Opacity;
        NotificationsEnabled = _settings.NotificationsEnabled;

        foreach (ThresholdOption option in Thresholds)
        {
            option.SetWithoutCallback(_settings.NotificationThresholds.Contains(option.Percent));
        }

        _loading = false;
    }

    /// <summary>
    /// Fills the language selection from the <see cref="LocalizationManager"/> and selects the active language
    /// (not the stored one: empty means "follow Windows", but the dialog shows the language actually in use).
    /// </summary>
    private void LoadLanguages()
    {
        LanguageOptions.Clear();
        foreach (LanguageInfo language in LocalizationManager.Instance.Languages)
        {
            LanguageOptions.Add(language);
        }

        SetProperty(ref _selectedLanguage, LocalizationManager.Instance.ActiveCulture, nameof(SelectedLanguage));
        UpdateLanguageCompleteness();
    }

    /// <summary>Reads the external language folder again and updates the selection (the active language stays).</summary>
    public void ReloadLanguages()
    {
        LocalizationManager.Instance.Reload();
        LoadLanguages();
    }

    /// <summary>Updates the completeness display of the active language.</summary>
    private void UpdateLanguageCompleteness()
    {
        LanguageInfo? info = LocalizationManager.Instance.Languages
            .FirstOrDefault(l => l.Culture == LocalizationManager.Instance.ActiveCulture);

        LanguageCompleteness = info is null
            ? string.Empty
            : Loc.T("Settings.Language.Completeness", (int)Math.Round(info.Completeness * 100));
    }

    /// <summary>Updates computed labels after a language change.</summary>
    private void OnCultureChanged(object? sender, EventArgs e)
    {
        foreach (ThemeOption option in ThemeOptions)
        {
            option.RefreshLabel();
        }

        foreach (ThresholdOption option in Thresholds)
        {
            option.RefreshLabel();
        }

        foreach (MonitorOption option in DisplayMonitorOptions)
        {
            option.RefreshLabel();
        }

        UpdateLanguageCompleteness();
    }

    /// <summary>Unsubscribes from the process-wide LocalizationManager (when the dialog closes).</summary>
    public void Detach() => LocalizationManager.Instance.CultureChanged -= OnCultureChanged;

    /// <summary>
    /// Takes Topmost/AutoHide from the settings without triggering apply callbacks. Called from outside
    /// when the values change without going through the dialog (e.g. the pin button in the widget), so the
    /// checkboxes do not go stale while the dialog is open.
    /// </summary>
    public void RefreshWindowStates() => ReloadMutualExclusive();

    /// <summary>Mirrors Topmost/AutoHide back after a change, because they are mutually exclusive.</summary>
    private void ReloadMutualExclusive()
    {
        _loading = true;
        Topmost = _settings.Topmost;
        AutoHide = _settings.AutoHide;
        _loading = false;
    }

    private void Reset()
    {
        _actions.ResetAll();
        LoadFromSettings();
    }
}
