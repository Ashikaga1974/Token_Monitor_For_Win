using System.IO;
using System.Windows;
using Microsoft.Win32;

namespace TokenMonitorForCcInWin.App.Theming;

/// <summary>
/// Detects the Windows app mode (light/dark), listens for changes at runtime and swaps the
/// matching color ResourceDictionary in the app resources. WPF does not switch the theme on
/// its own, so we read the mode from the registry and react to
/// <see cref="SystemEvents.UserPreferenceChanged"/>.
/// </summary>
public static class ThemeManager
{
    private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private const string AppsUseLightThemeValue = "AppsUseLightTheme";

    private static ResourceDictionary? _currentThemeDictionary;

    /// <summary>
    /// The currently active color scheme.
    /// </summary>
    public static AppTheme Current { get; private set; } = AppTheme.Dark;

    /// <summary>
    /// The chosen setting (System follows Windows, Light/Dark override it).
    /// </summary>
    public static ThemePreference Preference { get; private set; } = ThemePreference.System;

    /// <summary>
    /// Whether the light scheme is active (shortcut for drawing in code, e.g. BurnChart).
    /// </summary>
    public static bool IsLight => Current == AppTheme.Light;

    /// <summary>
    /// Raised after a theme change so that elements drawn in code can render again.
    /// </summary>
    public static event EventHandler? ThemeChanged;

    /// <summary>
    /// Resolves the active scheme from the setting, loads the matching dictionary and starts
    /// listening. Must be called before the windows are created so that DynamicResource bindings
    /// take effect.
    /// </summary>
    public static void Initialize(ThemePreference preference)
    {
        Preference = preference;
        Current = Resolve(preference);
        ApplyTheme(Current);
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
    }

    /// <summary>
    /// Sets the setting chosen by the user and applies the resulting scheme right away.
    /// </summary>
    public static void SetPreference(ThemePreference preference)
    {
        Preference = preference;
        AppTheme resolved = Resolve(preference);
        if (resolved == Current)
        {
            return;
        }

        Application.Current?.Dispatcher.Invoke(() =>
        {
            Current = resolved;
            ApplyTheme(resolved);
            ThemeChanged?.Invoke(null, EventArgs.Empty);
        });
    }

    /// <summary>
    /// Derives the concrete scheme from the setting (System -> Windows mode).
    /// </summary>
    private static AppTheme Resolve(ThemePreference preference) => preference switch
    {
        ThemePreference.Light => AppTheme.Light,
        ThemePreference.Dark => AppTheme.Dark,
        _ => DetectWindowsTheme(),
    };

    /// <summary>
    /// Stops listening for system changes (call on app exit).
    /// </summary>
    public static void Shutdown()
    {
        SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
    }

    private static void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        // Only follow the Windows mode if the user has not overridden it.
        // Theme changes come in under the "General" category.
        if (e.Category != UserPreferenceCategory.General || Preference != ThemePreference.System)
        {
            return;
        }

        AppTheme detected = DetectWindowsTheme();
        if (detected == Current)
        {
            return;
        }

        // SystemEvents can fire outside the UI thread -> swap resources on the dispatcher.
        Application.Current?.Dispatcher.Invoke(() =>
        {
            Current = detected;
            ApplyTheme(detected);
            ThemeChanged?.Invoke(null, EventArgs.Empty);
        });
    }

    private static void ApplyTheme(AppTheme theme)
    {
        if (Application.Current is null)
        {
            return;
        }

        var uri = new Uri($"pack://application:,,,/Themes/{theme}.xaml", UriKind.Absolute);
        var dict = new ResourceDictionary { Source = uri };

        var merged = Application.Current.Resources.MergedDictionaries;
        if (_currentThemeDictionary is not null)
        {
            merged.Remove(_currentThemeDictionary);
        }

        merged.Add(dict);
        _currentThemeDictionary = dict;
    }

    /// <summary>
    /// Reads the app mode from the registry. If the value is missing or unreadable, dark is used.
    /// </summary>
    private static AppTheme DetectWindowsTheme()
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(PersonalizeKey);
            if (key?.GetValue(AppsUseLightThemeValue) is int useLight)
            {
                return useLight == 0 ? AppTheme.Dark : AppTheme.Light;
            }
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            // Registry not readable -> keep the default
        }

        return AppTheme.Dark;
    }
}
