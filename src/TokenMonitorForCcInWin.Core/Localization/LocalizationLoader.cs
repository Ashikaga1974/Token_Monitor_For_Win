namespace TokenMonitorForCcInWin.Core.Localization;

/// <summary>
/// Loads and merges language catalogs. Built-in catalogs (shipped with the app) are the guaranteed
/// base. External user catalogs from a folder override them key by key, so a user can
/// both add a new language and fix single texts of a built-in one. Loading has no WPF
/// dependency and only reads files, so it stays unit-testable.
/// </summary>
public sealed class LocalizationLoader
{
    private readonly IReadOnlyList<LanguageCatalog> _builtIns;
    private readonly string _fallbackCulture;

    /// <param name="builtIns">Catalogs shipped with the app (embedded resources).</param>
    /// <param name="fallbackCulture">Language used as the invariant base. Must be among the built-in ones.</param>
    public LocalizationLoader(IEnumerable<LanguageCatalog> builtIns, string fallbackCulture = "en")
    {
        _builtIns = builtIns.ToList();
        _fallbackCulture = LocalizationData.Normalize(fallbackCulture);
    }

    /// <summary>
    /// Merges the built-in catalogs with the external ones in <paramref name="userLangDir"/> (if the
    /// folder exists). Broken external files are skipped with a warning instead of aborting the load.
    /// </summary>
    public LocalizationData Load(string? userLangDir)
    {
        var warnings = new List<string>();

        var builtInByCulture = new Dictionary<string, LanguageCatalog>(StringComparer.Ordinal);
        foreach (LanguageCatalog catalog in _builtIns)
        {
            builtInByCulture[LocalizationData.Normalize(catalog.Meta.Culture)] = catalog;
        }

        // External user catalogs per language (for duplicates, the file read last wins).
        var userByCulture = new Dictionary<string, LanguageCatalog>(StringComparer.Ordinal);
        foreach (LanguageCatalog catalog in LoadUserCatalogs(userLangDir, warnings))
        {
            userByCulture[LocalizationData.Normalize(catalog.Meta.Culture)] = catalog;
        }

        // The full key set comes from the built-in fallback catalog.
        IReadOnlyDictionary<string, string> baseStrings =
            builtInByCulture.TryGetValue(_fallbackCulture, out LanguageCatalog? fallback)
                ? fallback.Strings
                : new Dictionary<string, string>(StringComparer.Ordinal);

        var merged = new Dictionary<string, LanguageCatalog>(StringComparer.Ordinal);
        var languages = new List<LanguageInfo>();

        foreach (string culture in builtInByCulture.Keys.Union(userByCulture.Keys, StringComparer.Ordinal))
        {
            builtInByCulture.TryGetValue(culture, out LanguageCatalog? builtIn);
            userByCulture.TryGetValue(culture, out LanguageCatalog? user);

            LanguageCatalog mergedCatalog = Merge(culture, builtIn, user);
            merged[culture] = mergedCatalog;

            int translated = baseStrings.Keys.Count(key =>
                mergedCatalog.Strings.TryGetValue(key, out string? value) && !string.IsNullOrEmpty(value));

            languages.Add(new LanguageInfo(
                culture: culture,
                displayName: ResolveDisplayName(mergedCatalog, culture),
                isBuiltIn: builtIn is not null,
                hasUserOverride: user is not null,
                totalKeys: baseStrings.Count,
                translatedKeys: translated));
        }

        languages.Sort((a, b) => string.Compare(a.DisplayName, b.DisplayName, StringComparison.CurrentCultureIgnoreCase));

        return new LocalizationData(merged, languages, _fallbackCulture, warnings);
    }

    // Built-in texts first, user texts on top (non-empty user values win). For the name, a non-empty
    // user value wins too, so the name chosen by the translator shows up in the selection.
    private static LanguageCatalog Merge(string culture, LanguageCatalog? builtIn, LanguageCatalog? user)
    {
        var strings = new Dictionary<string, string>(StringComparer.Ordinal);

        if (builtIn is not null)
        {
            foreach (KeyValuePair<string, string> kv in builtIn.Strings)
            {
                strings[kv.Key] = kv.Value;
            }
        }

        if (user is not null)
        {
            foreach (KeyValuePair<string, string> kv in user.Strings)
            {
                // An empty user value must not wipe out a built-in translation.
                if (!string.IsNullOrEmpty(kv.Value))
                {
                    strings[kv.Key] = kv.Value;
                }
            }
        }

        LanguageMeta baseMeta = builtIn?.Meta ?? user?.Meta ?? new LanguageMeta();
        var meta = new LanguageMeta
        {
            Culture = culture,
            Name = FirstNonEmpty(user?.Meta.Name, builtIn?.Meta.Name, culture),
            Author = FirstNonEmpty(user?.Meta.Author, baseMeta.Author),
            AppVersion = FirstNonEmpty(user?.Meta.AppVersion, baseMeta.AppVersion),
        };

        return new LanguageCatalog(meta, strings, builtIn is not null, user?.SourcePath);
    }

    private static IEnumerable<LanguageCatalog> LoadUserCatalogs(string? userLangDir, List<string> warnings)
    {
        if (string.IsNullOrWhiteSpace(userLangDir) || !Directory.Exists(userLangDir))
        {
            yield break;
        }

        foreach (string path in Directory.EnumerateFiles(userLangDir, "*.json", SearchOption.TopDirectoryOnly))
        {
            string json;
            try
            {
                json = File.ReadAllText(path);
            }
            catch (IOException ex)
            {
                warnings.Add($"{Path.GetFileName(path)}: not readable ({ex.Message}).");
                continue;
            }

            if (!LocalizationCatalogSerializer.TryParse(json, isBuiltIn: false, sourcePath: path,
                    out LanguageCatalog? catalog, out string? error) || catalog is null)
            {
                warnings.Add($"{Path.GetFileName(path)}: invalid JSON ({error}).");
                continue;
            }

            if (string.IsNullOrWhiteSpace(catalog.Meta.Culture))
            {
                warnings.Add($"{Path.GetFileName(path)}: missing meta.culture – skipped.");
                continue;
            }

            yield return catalog;
        }
    }

    private static string ResolveDisplayName(LanguageCatalog catalog, string culture) =>
        string.IsNullOrWhiteSpace(catalog.Meta.Name) ? culture : catalog.Meta.Name;

    private static string FirstNonEmpty(params string?[] values)
    {
        foreach (string? value in values)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value;
            }
        }

        return string.Empty;
    }
}
