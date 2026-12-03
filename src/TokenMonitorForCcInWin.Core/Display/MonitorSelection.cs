namespace TokenMonitorForCcInWin.Core.Display;

/// <summary>
/// Pure helper logic for multi-monitor placement: choosing the home monitor of the widget. Kept free of
/// WinForms/WPF types so it stays unit-testable. Mirrors the VSCode Workspace Switcher.
/// </summary>
public static class MonitorSelection
{
    /// <summary>
    /// Returns the index of the monitor to place the widget on: the monitor with the preferred device name if
    /// it is (still) connected, otherwise the primary monitor, otherwise the first one.
    /// </summary>
    /// <param name="deviceNames">Device names of all connected monitors (e.g. <c>\\.\DISPLAY2</c>).</param>
    /// <param name="primaryIndex">Index of the primary monitor in <paramref name="deviceNames"/>, or -1.</param>
    /// <param name="preferredDeviceName">Configured device name; null/empty means "primary monitor".</param>
    /// <returns>Index into <paramref name="deviceNames"/>, or -1 if the list is empty.</returns>
    public static int SelectIndex(IReadOnlyList<string> deviceNames, int primaryIndex, string? preferredDeviceName)
    {
        ArgumentNullException.ThrowIfNull(deviceNames);

        if (deviceNames.Count == 0)
        {
            return -1;
        }

        if (!string.IsNullOrWhiteSpace(preferredDeviceName))
        {
            for (int i = 0; i < deviceNames.Count; i++)
            {
                if (string.Equals(deviceNames[i], preferredDeviceName, StringComparison.OrdinalIgnoreCase))
                {
                    return i;
                }
            }
        }

        return primaryIndex >= 0 && primaryIndex < deviceNames.Count ? primaryIndex : 0;
    }
}
