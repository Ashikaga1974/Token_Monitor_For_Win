using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using TokenMonitorForCcInWin.Core.Configuration;

namespace TokenMonitorForCcInWin.App.Configuration;

/// <summary>
/// Loads and saves the widget settings as JSON under %LOCALAPPDATA%\TokenMonitorForCcInWin.
/// </summary>
public sealed class WidgetSettingsStore
{
    // Store enums as plain text (e.g. "System"/"Light"/"Dark") so reordering them is safe.
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly string _settingsPath;

    /// <summary>
    /// Creates the store. Without a path, the default path in the app data directory is used.
    /// </summary>
    public WidgetSettingsStore(string? settingsPath = null)
    {
        _settingsPath = settingsPath ?? Path.Combine(ClaudePaths.AppDataDir, "widget-settings.json");
    }

    /// <summary>
    /// Loads the settings, or returns defaults if no file exists or it is invalid.
    /// </summary>
    public WidgetSettings Load()
    {
        if (!File.Exists(_settingsPath))
        {
            return new WidgetSettings();
        }

        try
        {
            string json = File.ReadAllText(_settingsPath);
            WidgetSettings settings = JsonSerializer.Deserialize<WidgetSettings>(json, SerializerOptions) ?? new WidgetSettings();

            // Convert the old language enum to a language code once and save it right away
            if (settings.MigrateLegacyLanguage())
            {
                Save(settings);
            }

            return settings;
        }
        catch (JsonException)
        {
            return new WidgetSettings();
        }
        catch (IOException)
        {
            return new WidgetSettings();
        }
    }

    /// <summary>
    /// Saves the settings. Write errors are swallowed on purpose,
    /// because missing persistence should not affect the widget.
    /// </summary>
    public void Save(WidgetSettings settings)
    {
        try
        {
            string? directory = Path.GetDirectoryName(_settingsPath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(_settingsPath, JsonSerializer.Serialize(settings, SerializerOptions));
        }
        catch (IOException)
        {
            // Persistence is optional
        }
    }
}
