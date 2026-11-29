namespace TokenMonitorForCcInWin.Core.Configuration;

/// <summary>
/// Resolves the paths of the local Claude Code configuration.
/// Honors the CLAUDE_CONFIG_DIR environment variable, like the Python backend.
/// </summary>
public static class ClaudePaths
{
    /// <summary>
    /// Directory of the Claude Code configuration. Default is %USERPROFILE%\.claude.
    /// Uses USERPROFILE instead of HOME on purpose: on some machines HOME points to a network drive,
    /// while the Claude data lives under the local profile.
    /// </summary>
    public static string ConfigDir
    {
        get
        {
            string? envDir = Environment.GetEnvironmentVariable("CLAUDE_CONFIG_DIR");
            if (!string.IsNullOrWhiteSpace(envDir))
            {
                return envDir;
            }

            string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            return Path.Combine(userProfile, ".claude");
        }
    }

    /// <summary>
    /// Path to .credentials.json with the OAuth token.
    /// </summary>
    public static string CredentialsPath => Path.Combine(ConfigDir, ".credentials.json");

    /// <summary>
    /// Path to the Claude Code settings.json.
    /// </summary>
    public static string SettingsPath => Path.Combine(ConfigDir, "settings.json");

    /// <summary>
    /// Directory of the Claude Code session transcripts (one subfolder with *.jsonl per project).
    /// </summary>
    public static string ProjectsDir => Path.Combine(ConfigDir, "projects");

    /// <summary>
    /// Data directory of this application under %LOCALAPPDATA%\TokenMonitorForCcInWin.
    /// Matches ~/.local/share/kde-claude-stat of the original Linux version.
    /// </summary>
    public static string AppDataDir
    {
        get
        {
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return Path.Combine(localAppData, "TokenMonitorForCcInWin");
        }
    }

    /// <summary>
    /// Path to the SQLite history database.
    /// </summary>
    public static string HistoryDbPath => Path.Combine(AppDataDir, "history.db");

    /// <summary>
    /// Folder for custom language files (*.json) that extend or override the built-in catalogs.
    /// </summary>
    public static string LanguageDir => Path.Combine(AppDataDir, "lang");
}
