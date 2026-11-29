using TokenMonitorForCcInWin.App;

namespace TokenMonitorForCcInWin.Tests;

/// <summary>
/// Tests for the app metadata shown in the header and the About dialog.
/// </summary>
public sealed class AppInfoTests
{
    [Fact]
    public void Version_HasDisplayFormat()
    {
        Assert.Matches(@"^v\d+\.\d+\.\d+$", AppInfo.Version);
    }

    [Fact]
    public void Copyright_ContainsYearManufacturerAndLicense()
    {
        Assert.Equal($"© {AppInfo.CopyrightYear} {AppInfo.Manufacturer} — {AppInfo.License}", AppInfo.Copyright);
    }
}
