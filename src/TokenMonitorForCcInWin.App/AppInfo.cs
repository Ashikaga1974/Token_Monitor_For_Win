namespace TokenMonitorForCcInWin.App;

/// <summary>
/// Central, static application metadata for the header and the About dialog. The version comes from the
/// assembly (maintained via &lt;Version&gt; in the .csproj). The other values are kept here so there is
/// only one source. Values match the VSCode Workspace Switcher.
/// </summary>
public static class AppInfo
{
    /// <summary>Manufacturer name.</summary>
    public const string Manufacturer = "Buells-United";

    /// <summary>Project website (shown as a link in the About dialog).</summary>
    public const string Website = "https://buells-united.com";

    /// <summary>Copyright year. Fixed on purpose so it matches the license.</summary>
    public const string CopyrightYear = "2026";

    /// <summary>License name.</summary>
    public const string License = "MIT License";

    /// <summary>Display version in the format "v1.0.0" from the assembly, empty if not available.</summary>
    public static string Version
    {
        get
        {
            Version? version = typeof(AppInfo).Assembly.GetName().Version;
            return version is null ? string.Empty : $"v{version.Major}.{version.Minor}.{version.Build}";
        }
    }

    /// <summary>Copyright line including the license, e.g. "© 2026 Buells-United — MIT License".</summary>
    public static string Copyright => $"© {CopyrightYear} {Manufacturer} — {License}";
}
