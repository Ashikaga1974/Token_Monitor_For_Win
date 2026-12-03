using TokenMonitorForCcInWin.App.Configuration;
using TokenMonitorForCcInWin.Core.Display;

namespace TokenMonitorForCcInWin.Tests;

/// <summary>
/// Tests for choosing the home monitor and clipping the widget to it.
/// </summary>
public sealed class MonitorSelectionTests
{
    private static readonly string[] Devices = [@"\\.\DISPLAY3", @"\\.\DISPLAY2"];

    [Fact]
    public void SelectIndex_WithoutPreference_ReturnsPrimary()
    {
        Assert.Equal(1, MonitorSelection.SelectIndex(Devices, primaryIndex: 1, preferredDeviceName: null));
    }

    [Fact]
    public void SelectIndex_PreferenceConnected_ReturnsPreference()
    {
        Assert.Equal(0, MonitorSelection.SelectIndex(Devices, 1, @"\\.\display3"));
    }

    [Fact]
    public void SelectIndex_PreferenceDisconnected_FallsBackToPrimary()
    {
        Assert.Equal(1, MonitorSelection.SelectIndex(Devices, 1, @"\\.\DISPLAY9"));
    }

    [Fact]
    public void SelectIndex_InvalidPrimaryIndex_ReturnsFirst()
    {
        Assert.Equal(0, MonitorSelection.SelectIndex(Devices, -1, null));
    }

    [Fact]
    public void SelectIndex_NoMonitors_ReturnsMinusOne()
    {
        Assert.Equal(-1, MonitorSelection.SelectIndex([], 0, null));
    }

    [Fact]
    public void DisplayMonitor_DefaultIsPrimary_AndResetRestoresIt()
    {
        var settings = new WidgetSettings { DisplayMonitor = @"\\.\DISPLAY3" };

        settings.ResetToDefaults();

        Assert.Null(settings.DisplayMonitor);
        Assert.Null(new WidgetSettings().DisplayMonitor);
    }
}
