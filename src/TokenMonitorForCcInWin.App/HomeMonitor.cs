using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using TokenMonitorForCcInWin.Core.Display;
using Screen = System.Windows.Forms.Screen;

namespace TokenMonitorForCcInWin.App;

/// <summary>
/// Resolves the "home monitor" of the widget and converts its work area to device-independent pixels. The
/// widget deliberately does NOT derive its monitor from its current position: hidden at an inner monitor edge,
/// most of the window lies on the neighboring monitor, and <c>Screen.FromHandle</c> would then pull it over
/// there. Mirrors the VSCode Workspace Switcher.
/// </summary>
public static class HomeMonitor
{
    /// <summary>
    /// Returns the screen with the given device name, falling back to the primary monitor if it is null or
    /// no longer connected.
    /// </summary>
    public static Screen Resolve(string? deviceName)
    {
        Screen[] screens = Screen.AllScreens;
        int index = MonitorSelection.SelectIndex(
            screens.Select(s => s.DeviceName).ToArray(),
            Array.FindIndex(screens, s => s.Primary),
            deviceName);

        return index >= 0 ? screens[index] : Screen.PrimaryScreen!;
    }

    /// <summary>Work area (without taskbar) of the home monitor in DIP, scaled with the DPI of <paramref name="window"/>.</summary>
    public static Rect GetWorkArea(Window window, string? deviceName)
    {
        System.Drawing.Rectangle wa = Resolve(deviceName).WorkingArea;
        DpiScale dpi = VisualTreeHelper.GetDpi(window);

        return new Rect(
            wa.Left / dpi.DpiScaleX,
            wa.Top / dpi.DpiScaleY,
            wa.Width / dpi.DpiScaleX,
            wa.Height / dpi.DpiScaleY);
    }

    /// <summary>
    /// Device name of the monitor the window currently lies on (mostly), or null if it has no handle yet.
    /// Used after a manual drag to adopt the drop monitor as the new home.
    /// </summary>
    public static string? CurrentDeviceName(Window window)
    {
        nint handle = new WindowInteropHelper(window).Handle;
        return handle == 0 ? null : Screen.FromHandle(handle).DeviceName;
    }

    /// <summary>Device names and resolutions of all connected monitors, in system order.</summary>
    public static IReadOnlyList<(string DeviceName, int Width, int Height)> GetMonitors() =>
        [.. Screen.AllScreens.Select(s => (s.DeviceName, s.Bounds.Width, s.Bounds.Height))];
}
