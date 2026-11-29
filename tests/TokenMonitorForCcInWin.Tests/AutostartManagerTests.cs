using TokenMonitorForCcInWin.Core.Configuration;

namespace TokenMonitorForCcInWin.Tests;

/// <summary>
/// Tests for the autostart logic. Registry access is replaced by an in-memory fake.
/// </summary>
public sealed class AutostartManagerTests
{
    private const string ExePath = @"C:\Program Files\Token Monitor for CC in Win\TokenMonitorForCcInWin.App.exe";

    [Fact]
    public void IsEnabled_KeinEintrag_LiefertFalse()
    {
        var registry = new FakeAutostartRegistry();
        var manager = new AutostartManager(registry, ExePath);

        Assert.False(manager.IsEnabled());
    }

    [Fact]
    public void IsEnabled_EintragVorhanden_LiefertTrue()
    {
        var registry = new FakeAutostartRegistry();
        registry.SetValue("TokenMonitorForCcInWin", "egal");
        var manager = new AutostartManager(registry, ExePath);

        Assert.True(manager.IsEnabled());
    }

    [Fact]
    public void SetEnabled_True_SchreibtPfadInAnfuehrungszeichen()
    {
        var registry = new FakeAutostartRegistry();
        var manager = new AutostartManager(registry, ExePath);

        manager.SetEnabled(true);

        Assert.Equal($"\"{ExePath}\"", registry.GetValue("TokenMonitorForCcInWin"));
    }

    [Fact]
    public void SetEnabled_False_EntferntEintrag()
    {
        var registry = new FakeAutostartRegistry();
        registry.SetValue("TokenMonitorForCcInWin", $"\"{ExePath}\"");
        var manager = new AutostartManager(registry, ExePath);

        manager.SetEnabled(false);

        Assert.Null(registry.GetValue("TokenMonitorForCcInWin"));
        Assert.False(manager.IsEnabled());
    }

    [Fact]
    public void SetEnabled_True_OhnePfad_WirftInvalidOperationException()
    {
        var registry = new FakeAutostartRegistry();
        var manager = new AutostartManager(registry, string.Empty);

        Assert.Throws<InvalidOperationException>(() => manager.SetEnabled(true));
    }

    [Fact]
    public void SetEnabled_NutztKonfiguriertenNamen()
    {
        var registry = new FakeAutostartRegistry();
        var manager = new AutostartManager(registry, ExePath, valueName: "EigenerName");

        manager.SetEnabled(true);

        Assert.Equal($"\"{ExePath}\"", registry.GetValue("EigenerName"));
        Assert.Null(registry.GetValue("TokenMonitorForCcInWin"));
    }

    [Fact]
    public void MigrateLegacyEntry_AlterEintragAktiv_UebertraegtAutostartUndLoeschtAlt()
    {
        var registry = new FakeAutostartRegistry();
        registry.SetValue("TokenMonitor", $"\"C:\\alt\\TokenMonitor.App.exe\"");
        var manager = new AutostartManager(registry, ExePath);

        manager.MigrateLegacyEntry("TokenMonitor");

        Assert.Null(registry.GetValue("TokenMonitor"));
        Assert.Equal($"\"{ExePath}\"", registry.GetValue("TokenMonitorForCcInWin"));
    }

    [Fact]
    public void MigrateLegacyEntry_KeinAlterEintrag_TutNichts()
    {
        var registry = new FakeAutostartRegistry();
        var manager = new AutostartManager(registry, ExePath);

        manager.MigrateLegacyEntry("TokenMonitor");

        Assert.Null(registry.GetValue("TokenMonitor"));
        Assert.Null(registry.GetValue("TokenMonitorForCcInWin"));
    }

    [Fact]
    public void MigrateLegacyEntry_NeuerEintragBereitsVorhanden_UeberschreibtNichtUndLoeschtAlt()
    {
        var registry = new FakeAutostartRegistry();
        registry.SetValue("TokenMonitor", "\"C:\\alt\\TokenMonitor.App.exe\"");
        registry.SetValue("TokenMonitorForCcInWin", "\"C:\\neu\\vorhanden.exe\"");
        var manager = new AutostartManager(registry, ExePath);

        manager.MigrateLegacyEntry("TokenMonitor");

        Assert.Null(registry.GetValue("TokenMonitor"));
        // The existing new entry stays unchanged (no second Enable)
        Assert.Equal("\"C:\\neu\\vorhanden.exe\"", registry.GetValue("TokenMonitorForCcInWin"));
    }

    /// <summary>
    /// In-memory replacement for the registry autostart store.
    /// </summary>
    private sealed class FakeAutostartRegistry : IAutostartRegistry
    {
        private readonly Dictionary<string, string> _values = new(StringComparer.OrdinalIgnoreCase);

        public string? GetValue(string name) => _values.TryGetValue(name, out string? value) ? value : null;

        public void SetValue(string name, string value) => _values[name] = value;

        public void DeleteValue(string name) => _values.Remove(name);
    }
}
