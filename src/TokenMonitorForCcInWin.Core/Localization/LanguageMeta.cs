namespace TokenMonitorForCcInWin.Core.Localization;

/// <summary>
/// Metadata block of a language catalog (the "meta" object of the JSON file).
/// </summary>
public sealed class LanguageMeta
{
    /// <summary>BCP 47 language code, e.g. "de", "en", "fr".</summary>
    public string Culture { get; set; } = string.Empty;

    /// <summary>Readable language name for the selection list, e.g. "Deutsch", "Français".</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Optional name of the translator of a custom language file.</summary>
    public string Author { get; set; } = string.Empty;

    /// <summary>App version the catalog was written against (hints at outdated files).</summary>
    public string AppVersion { get; set; } = string.Empty;
}
