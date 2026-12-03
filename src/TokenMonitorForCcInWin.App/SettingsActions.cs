using TokenMonitorForCcInWin.App.Theming;

namespace TokenMonitorForCcInWin.App;

/// <summary>
/// Groups the callbacks the settings dialog uses to apply changes to the running
/// application. Mutually exclusive states (Topmost/AutoHide) as well as autostart, theme and
/// notifications go through the app callbacks on purpose, so the existing normalization and
/// save logic is reused. The view model writes the remaining (simple) values into the
/// settings itself.
/// </summary>
/// <param name="GetAutostart">Returns whether Windows autostart is enabled.</param>
/// <param name="SetAutostart">Enables/disables Windows autostart.</param>
/// <param name="SetTheme">Sets the theme setting and applies the scheme.</param>
/// <param name="SetLanguage">Sets the language (culture code), applies it live and saves it.</param>
/// <param name="SetTopmost">Sets "always on top" (turns off AutoHide if needed).</param>
/// <param name="SetAutoHide">Sets "auto-hide at screen edge" (turns off Topmost if needed).</param>
/// <param name="SetDisplayMonitor">Sets the monitor the widget is placed on (device name, null = primary).</param>
/// <param name="ApplyOpacity">Applies the opacity to the running window.</param>
/// <param name="ApplyUpdateInterval">Applies the refresh interval to the timer.</param>
/// <param name="SetNotificationsEnabled">Enables/disables threshold notifications.</param>
/// <param name="SetThresholdActive">Enables/disables a threshold (in percent).</param>
/// <param name="ResetAll">Resets all settings to defaults after asking for confirmation.</param>
public sealed record SettingsActions(
    Func<bool> GetAutostart,
    Action<bool> SetAutostart,
    Action<ThemePreference> SetTheme,
    Action<string> SetLanguage,
    Action<bool> SetTopmost,
    Action<bool> SetAutoHide,
    Action<string?> SetDisplayMonitor,
    Action<double> ApplyOpacity,
    Action ApplyUpdateInterval,
    Action<bool> SetNotificationsEnabled,
    Action<int, bool> SetThresholdActive,
    Action ResetAll);
