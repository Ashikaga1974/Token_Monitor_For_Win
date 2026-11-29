namespace TokenMonitorForCcInWin.Core.Configuration;

/// <summary>
/// Abstraction over where the autostart entry is stored (usually the Windows Run key).
/// Makes the autostart manager testable without real registry access.
/// </summary>
public interface IAutostartRegistry
{
    /// <summary>
    /// Reads the value of the autostart entry with the given name, or null if it does not exist.
    /// </summary>
    string? GetValue(string name);

    /// <summary>
    /// Sets the autostart entry with the given name to the value.
    /// </summary>
    void SetValue(string name, string value);

    /// <summary>
    /// Removes the autostart entry with the given name, if it exists.
    /// </summary>
    void DeleteValue(string name);
}
