namespace TokenMonitorForCcInWin.Core.Configuration;

/// <summary>
/// Controls whether the application starts automatically at Windows login. The entry in the
/// autostart store itself is what counts (not the widget settings), so an external change
/// (such as manually removing the Run key entry) is detected correctly.
/// </summary>
public sealed class AutostartManager
{
    private readonly IAutostartRegistry _registry;
    private readonly string _executablePath;
    private readonly string _valueName;

    /// <summary>
    /// Creates the manager. Without a path, the path of the running application is used.
    /// </summary>
    public AutostartManager(IAutostartRegistry registry, string? executablePath = null, string valueName = "TokenMonitorForCcInWin")
    {
        _registry = registry;
        // ProcessPath points to the native .exe of the WPF host, not to the managed DLL
        _executablePath = executablePath ?? Environment.ProcessPath ?? string.Empty;
        _valueName = valueName;
    }

    /// <summary>
    /// Whether autostart is currently registered.
    /// </summary>
    public bool IsEnabled() => _registry.GetValue(_valueName) is not null;

    /// <summary>
    /// Enables or disables autostart.
    /// </summary>
    public void SetEnabled(bool enabled)
    {
        if (enabled)
        {
            Enable();
        }
        else
        {
            Disable();
        }
    }

    /// <summary>
    /// Registers the application for autostart. The path is wrapped in quotes so that
    /// spaces in the install path are not treated as argument separators.
    /// </summary>
    private void Enable()
    {
        if (string.IsNullOrEmpty(_executablePath))
        {
            throw new InvalidOperationException("Pfad der ausführbaren Datei konnte nicht ermittelt werden.");
        }

        _registry.SetValue(_valueName, $"\"{_executablePath}\"");
    }

    /// <summary>
    /// Removes the application from autostart.
    /// </summary>
    private void Disable() => _registry.DeleteValue(_valueName);

    /// <summary>
    /// Cleans up an autostart entry under an earlier value name (e.g. after the application
    /// was renamed). If the old entry existed, the autostart choice is carried over to the current
    /// value name before the old entry is deleted. This keeps autostart enabled if the user
    /// turned it on, and leaves no orphaned entry in the Run key.
    /// </summary>
    public void MigrateLegacyEntry(string legacyValueName)
    {
        if (string.Equals(legacyValueName, _valueName, StringComparison.Ordinal))
        {
            return;
        }

        if (_registry.GetValue(legacyValueName) is null)
        {
            return;
        }

        // Autostart was active under the old name: make sure it is set under the new name if it is not yet
        if (!IsEnabled())
        {
            Enable();
        }

        _registry.DeleteValue(legacyValueName);
    }
}
