using System.IO;
using System.Reflection;
using TokenMonitorForCcInWin.Core.Localization;

namespace TokenMonitorForCcInWin.App.Localization;

/// <summary>
/// Reads the catalogs shipped with the app from the embedded resources (Resources\Lang\*.json).
/// They are the guaranteed fallback base, so the UI is never left untranslated.
/// </summary>
public static class BuiltInCatalogProvider
{
    // Logical resource names look like "TokenMonitorForCcInWin.App.Resources.Lang.en.json".
    private const string ResourceMarker = ".Resources.Lang.";

    /// <summary>Loads and parses all embedded language catalogs. Invalid ones are skipped.</summary>
    public static IReadOnlyList<LanguageCatalog> Load()
    {
        Assembly assembly = typeof(BuiltInCatalogProvider).Assembly;
        var catalogs = new List<LanguageCatalog>();

        foreach (string resourceName in assembly.GetManifestResourceNames())
        {
            if (!resourceName.Contains(ResourceMarker, StringComparison.Ordinal)
                || !resourceName.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            using Stream? stream = assembly.GetManifestResourceStream(resourceName);
            if (stream is null)
            {
                continue;
            }

            using var reader = new StreamReader(stream);
            string json = reader.ReadToEnd();

            if (LocalizationCatalogSerializer.TryParse(json, isBuiltIn: true, sourcePath: null,
                    out LanguageCatalog? catalog, out _) && catalog is not null)
            {
                catalogs.Add(catalog);
            }
        }

        return catalogs;
    }
}
