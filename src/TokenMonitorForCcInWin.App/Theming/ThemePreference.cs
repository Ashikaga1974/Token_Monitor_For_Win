namespace TokenMonitorForCcInWin.App.Theming;

/// <summary>
/// Theme setting the user can choose. <see cref="System"/> follows the Windows app mode,
/// <see cref="Light"/> and <see cref="Dark"/> override it.
/// </summary>
public enum ThemePreference
{
    /// <summary>Follows the Windows app mode (default).</summary>
    System,

    /// <summary>Forces the light scheme.</summary>
    Light,

    /// <summary>Forces the dark scheme.</summary>
    Dark,
}
