namespace TokenMonitorForCcInWin.Core.Localization;

/// <summary>
/// Merged result of built-in and external catalogs: the effective catalog per language,
/// the selection list, the fallback language and load warnings. Also contains the translation fallback chain,
/// so the resolution logic stays testable without WPF.
/// </summary>
public sealed class LocalizationData
{
    private readonly IReadOnlyDictionary<string, LanguageCatalog> _catalogs;

    public LocalizationData(
        IReadOnlyDictionary<string, LanguageCatalog> catalogs,
        IReadOnlyList<LanguageInfo> languages,
        string fallbackCulture,
        IReadOnlyList<string> warnings)
    {
        _catalogs = catalogs;
        Languages = languages;
        FallbackCulture = fallbackCulture;
        Warnings = warnings;
    }

    /// <summary>Available languages for the selection list, sorted by display name.</summary>
    public IReadOnlyList<LanguageInfo> Languages { get; }

    /// <summary>Language used as the last fallback (the invariant base, "en").</summary>
    public string FallbackCulture { get; }

    /// <summary>Non-fatal problems while loading external files.</summary>
    public IReadOnlyList<string> Warnings { get; }

    /// <summary>Returns the merged catalog of a language, or null if the language is unknown.</summary>
    public LanguageCatalog? Find(string? culture)
    {
        if (string.IsNullOrWhiteSpace(culture))
        {
            return null;
        }

        return _catalogs.TryGetValue(Normalize(culture), out LanguageCatalog? catalog) ? catalog : null;
    }

    /// <summary>True if a catalog exists for the language.</summary>
    public bool HasCulture(string? culture) => Find(culture) is not null;

    /// <summary>
    /// Resolves a key along the fallback chain: active language -> fallback language -> the
    /// key itself. A value that exists but is empty counts as missing and falls through.
    /// </summary>
    public string Resolve(string? culture, string key)
    {
        if (TryValue(Find(culture), key, out string value))
        {
            return value;
        }

        if (!string.Equals(culture, FallbackCulture, StringComparison.OrdinalIgnoreCase)
            && TryValue(Find(FallbackCulture), key, out value))
        {
            return value;
        }

        return key;
    }

    private static bool TryValue(LanguageCatalog? catalog, string key, out string value)
    {
        if (catalog is not null
            && catalog.Strings.TryGetValue(key, out string? raw)
            && !string.IsNullOrEmpty(raw))
        {
            value = raw;
            return true;
        }

        value = string.Empty;
        return false;
    }

    /// <summary>Normalizes a language code for case-insensitive comparison (trim + lower).</summary>
    public static string Normalize(string culture) => culture.Trim().ToLowerInvariant();
}
