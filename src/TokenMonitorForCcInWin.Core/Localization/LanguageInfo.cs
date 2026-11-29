namespace TokenMonitorForCcInWin.Core.Localization;

/// <summary>
/// Display information about an available language for the selection list. Completeness is
/// measured against the fallback catalog ("en"), so an incomplete translation can be recognized as such.
/// </summary>
public sealed class LanguageInfo
{
    public LanguageInfo(
        string culture,
        string displayName,
        bool isBuiltIn,
        bool hasUserOverride,
        int totalKeys,
        int translatedKeys)
    {
        Culture = culture;
        DisplayName = displayName;
        IsBuiltIn = isBuiltIn;
        HasUserOverride = hasUserOverride;
        TotalKeys = totalKeys;
        TranslatedKeys = translatedKeys;
    }

    /// <summary>BCP 47 language code (lowercase), e.g. "de".</summary>
    public string Culture { get; }

    /// <summary>Name in the selection list, e.g. "Deutsch".</summary>
    public string DisplayName { get; }

    /// <summary>Whether a built-in catalog provides this language.</summary>
    public bool IsBuiltIn { get; }

    /// <summary>Whether an external user file contributes to this language.</summary>
    public bool HasUserOverride { get; }

    /// <summary>Number of keys in the fallback catalog (the full key set).</summary>
    public int TotalKeys { get; }

    /// <summary>Number of fallback keys that have a non-empty value in this language.</summary>
    public int TranslatedKeys { get; }

    /// <summary>Share of translated keys in the range 0..1 (1 if there is no base key set).</summary>
    public double Completeness => TotalKeys == 0 ? 1.0 : (double)TranslatedKeys / TotalKeys;
}
