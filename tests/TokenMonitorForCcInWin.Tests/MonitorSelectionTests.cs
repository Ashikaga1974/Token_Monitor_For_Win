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
    public void ComputeHorizontalClip_WindowFullyOnMonitor_FullWidth()
    {
        Assert.Equal((0d, 300d), MonitorSelection.ComputeHorizontalClip(100, 300, 0, 2752));
    }

    [Fact]
    public void ComputeHorizontalClip_HiddenAtRightInnerEdge_OnlyPeekStripVisible()
    {
        Assert.Equal((0d, 6d), MonitorSelection.ComputeHorizontalClip(-6, 300, -1536, 0));
    }

    [Fact]
    public void ComputeHorizontalClip_WindowBesideMonitor_ZeroWidth()
    {
        Assert.Equal((0d, 0d), MonitorSelection.ComputeHorizontalClip(-500, 300, 0, 2752));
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
