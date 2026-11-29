using TokenMonitorForCcInWin.Core.Configuration;

namespace TokenMonitorForCcInWin.Tests;

/// <summary>
/// Tests for carrying over the AppData files from the folder used before the rename.
/// The target directory (ClaudePaths.AppDataDir) is not affected by CLAUDE_CONFIG_DIR,
/// so these tests only check the copy behavior with a temporary legacy folder that
/// either happens to match the target folder or does not exist.
/// </summary>
public sealed class AppDataMigrationTests
{
    [Fact]
    public void MigrateLegacyAppData_KeinLegacyOrdner_KopiertNichts()
    {
        string nichtVorhanden = "TokenMonitor_" + Guid.NewGuid().ToString("N");

        int copied = AppDataMigration.MigrateLegacyAppData(nichtVorhanden, ["history.db"]);

        Assert.Equal(0, copied);
    }

    [Fact]
    public void MigrateLegacyAppData_LegacyGleichZiel_KopiertNichts()
    {
        // The real AppData folder name of this app is both source and target.
        string targetFolderName = Path.GetFileName(ClaudePaths.AppDataDir);

        int copied = AppDataMigration.MigrateLegacyAppData(targetFolderName, ["history.db"]);

        Assert.Equal(0, copied);
    }
}
