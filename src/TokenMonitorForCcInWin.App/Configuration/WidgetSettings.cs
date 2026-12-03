using TokenMonitorForCcInWin.App.Theming;

namespace TokenMonitorForCcInWin.App.Configuration;

/// <summary>
/// Persistable settings of the desktop widget.
/// </summary>
public sealed class WidgetSettings
{
    /// <summary>
    /// BCP 47 language code of the UI, e.g. "de", "en", "fr". Empty means: follow the Windows UI language,
    /// otherwise English. Stored as plain text so custom language files work without an enum.
    /// </summary>
    public string Language { get; set; } = string.Empty;

    /// <summary>
    /// Converts values of the former language enum ("English"/"German") to language codes. Other values
    /// stay unchanged. Returns true if a migration happened.
    /// </summary>
    public bool MigrateLegacyLanguage()
    {
        string? migrated = Language switch
        {
            "English" => "en",
            "German" => "de",
            _ => null,
        };

        if (migrated is null)
        {
            return false;
        }

        Language = migrated;
        return true;
    }

    /// <summary>
    /// Color scheme chosen by the user. The default follows the Windows mode.
    /// </summary>
    public ThemePreference Theme { get; set; } = ThemePreference.System;

    /// <summary>
    /// Refresh interval in seconds (15s to 300s makes sense).
    /// </summary>
    public int UpdateIntervalSeconds { get; set; } = 30;

    /// <summary>
    /// Whether the window always stays on top.
    /// </summary>
    public bool Topmost { get; set; } = true;

    /// <summary>
    /// Whether the window hides at the right screen edge (only a narrow tab stays
    /// visible) and slides in only when the mouse touches the edge.
    /// </summary>
    public bool AutoHide { get; set; }

    /// <summary>
    /// Device name of the monitor the widget is placed on (e.g. <c>\\.\DISPLAY2</c>). Null means the primary
    /// monitor; a monitor that is no longer connected also falls back to the primary one.
    /// </summary>
    public string? DisplayMonitor { get; set; }

    /// <summary>
    /// Last remembered X position of the window, or null for the default placement.
    /// </summary>
    public double? Left { get; set; }

    /// <summary>
    /// Legacy: last remembered Y position of the top edge. Only read to migrate to
    /// <see cref="Bottom"/>. Newer versions store the bottom edge.
    /// </summary>
    public double? Top { get; set; }

    /// <summary>
    /// Last remembered Y position of the window's bottom edge, or null for the default
    /// placement. The widget is anchored at the bottom: it grows upward so that controls
    /// shown or hidden at runtime do not push the position down.
    /// </summary>
    public double? Bottom { get; set; }

    /// <summary>
    /// Window opacity (0.3 to 1.0).
    /// </summary>
    public double Opacity { get; set; } = 0.95;

    /// <summary>
    /// Whether threshold notifications (tray balloon) are shown.
    /// </summary>
    public bool NotificationsEnabled { get; set; } = true;

    /// <summary>
    /// Usage thresholds in percent. Crossing one triggers a notification.
    /// </summary>
    public List<int> NotificationThresholds { get; set; } = [80, 95];

    /// <summary>
    /// Resets all values to their defaults (including the window position). The defaults
    /// come from a fresh instance so there is only one source for them.
    /// </summary>
    public void ResetToDefaults()
    {
        var defaults = new WidgetSettings();
        Language = defaults.Language;
        Theme = defaults.Theme;
        UpdateIntervalSeconds = defaults.UpdateIntervalSeconds;
        Topmost = defaults.Topmost;
        AutoHide = defaults.AutoHide;
        DisplayMonitor = defaults.DisplayMonitor;
        Left = defaults.Left;
        Top = defaults.Top;
        Bottom = defaults.Bottom;
        Opacity = defaults.Opacity;
        NotificationsEnabled = defaults.NotificationsEnabled;
        NotificationThresholds = defaults.NotificationThresholds;
    }
}
