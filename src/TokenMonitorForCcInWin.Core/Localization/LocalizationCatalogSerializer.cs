using System.Text.Json;
using System.Text.Json.Serialization;

namespace TokenMonitorForCcInWin.Core.Localization;

/// <summary>
/// Parses language catalogs from JSON and creates template files. Parsing never throws on invalid input.
/// Callers get a success flag plus an error text, so a broken user file does not crash the app
/// but is simply skipped.
/// </summary>
public static class LocalizationCatalogSerializer
{
    private static readonly JsonSerializerOptions ReadOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        WriteIndented = true,
        // Keeps the template editable by hand: do not escape umlauts/accents.
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>
    /// Tries to parse a catalog from JSON. Returns false with <paramref name="error"/> if the JSON
    /// is invalid. Keys are case-sensitive (exact keys).
    /// </summary>
    public static bool TryParse(
        string json,
        bool isBuiltIn,
        string? sourcePath,
        out LanguageCatalog? catalog,
        out string? error)
    {
        catalog = null;
        error = null;

        try
        {
            CatalogDto? dto = JsonSerializer.Deserialize<CatalogDto>(json, ReadOptions);
            if (dto is null)
            {
                error = "Empty or null catalog.";
                return false;
            }

            var meta = dto.Meta ?? new LanguageMeta();
            var strings = dto.Strings is null
                ? new Dictionary<string, string>(StringComparer.Ordinal)
                : new Dictionary<string, string>(dto.Strings, StringComparer.Ordinal);

            catalog = new LanguageCatalog(meta, strings, isBuiltIn, sourcePath);
            return true;
        }
        catch (JsonException ex)
        {
            error = ex.Message;
            return false;
        }
    }

    /// <summary>
    /// Builds a template from a base catalog: all keys are included and the values are the
    /// (English) base texts, so translators see the original text as context. The language code in
    /// the metadata is set to the requested target language.
    /// </summary>
    public static string CreateTemplateJson(LanguageCatalog baseCatalog, string targetCulture, string appVersion)
    {
        var dto = new CatalogDto
        {
            Meta = new LanguageMeta
            {
                Culture = targetCulture,
                Name = targetCulture,
                Author = string.Empty,
                AppVersion = appVersion,
            },
            // Keep the order of the base so related keys stay grouped.
            Strings = baseCatalog.Strings.ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.Ordinal),
        };

        return JsonSerializer.Serialize(dto, WriteOptions);
    }

    // Serialized form of a catalog file. Mapped to the immutable LanguageCatalog after parsing.
    private sealed class CatalogDto
    {
        public LanguageMeta? Meta { get; set; }
        public Dictionary<string, string>? Strings { get; set; }
    }
}
