namespace TokenMonitorForCcInWin.Core.Configuration;

/// <summary>
/// Takes over the user data (history DB, widget settings) once from an earlier
/// AppData folder that was used before the application was renamed. Without this migration
/// the renamed build would start with an empty database and the whole history would be missing.
/// </summary>
public static class AppDataMigration
{
    /// <summary>
    /// Copies the given files from <paramref name="legacyFolderName"/> (below
    /// %LOCALAPPDATA%) into the current data directory. A file is only copied if the source file
    /// exists and the target has no file with the same name yet, so existing (newer) data
    /// is never overwritten. The old folder is left unchanged.
    /// </summary>
    /// <returns>Number of files actually copied.</returns>
    public static int MigrateLegacyAppData(string legacyFolderName, IReadOnlyCollection<string> fileNames)
    {
        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string legacyDir = Path.Combine(localAppData, legacyFolderName);
        string targetDir = ClaudePaths.AppDataDir;

        // Old folder is the same as the new one (e.g. no rename) or does not exist -> nothing to do
        if (string.Equals(Path.GetFullPath(legacyDir), Path.GetFullPath(targetDir), StringComparison.OrdinalIgnoreCase)
            || !Directory.Exists(legacyDir))
        {
            return 0;
        }

        Directory.CreateDirectory(targetDir);

        int copied = 0;
        foreach (string fileName in fileNames)
        {
            string source = Path.Combine(legacyDir, fileName);
            string target = Path.Combine(targetDir, fileName);

            if (File.Exists(source) && !File.Exists(target))
            {
                File.Copy(source, target);
                copied++;
            }
        }

        return copied;
    }
}
