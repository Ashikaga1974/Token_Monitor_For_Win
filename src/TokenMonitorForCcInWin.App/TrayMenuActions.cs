namespace TokenMonitorForCcInWin.App;

/// <summary>
/// Groups the callbacks of the minimal tray context menu. The actual settings (theme,
/// autostart, always on top, auto-hide, opacity, refresh, notifications, reset) have lived
/// in the settings dialog since it was introduced, no longer in the tray.
/// </summary>
/// <param name="OnShow">Shows the widget window.</param>
/// <param name="OnShowSettings">Opens the settings dialog.</param>
/// <param name="OnExit">Exits the application.</param>
public sealed record TrayMenuActions(
    Action OnShow,
    Action OnShowSettings,
    Action OnExit);
