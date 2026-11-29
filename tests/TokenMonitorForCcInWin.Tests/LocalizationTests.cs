using System.Text.RegularExpressions;
using TokenMonitorForCcInWin.App.Configuration;
using TokenMonitorForCcInWin.App.Localization;
using TokenMonitorForCcInWin.Core.Localization;

namespace TokenMonitorForCcInWin.Tests;

/// <summary>
/// Tests for the JSON-based localization: loading/merging the catalogs, fallback chain, templates,
/// migration of the old language setting and consistency of the built-in catalogs.
/// </summary>
public sealed partial class LocalizationTests : IDisposable
{
    private readonly string _langDir =
        Path.Combine(Path.GetTempPath(), "LocalizationTests_" + Guid.NewGuid().ToString("N"));

    public LocalizationTests() => Directory.CreateDirectory(_langDir);

    public void Dispose() => Directory.Delete(_langDir, recursive: true);

    private static LanguageCatalog Catalog(string culture, string name, params (string Key, string Value)[] strings) =>
        new(new LanguageMeta { Culture = culture, Name = name },
            strings.ToDictionary(s => s.Key, s => s.Value, StringComparer.Ordinal),
            isBuiltIn: true, sourcePath: null);

    private static readonly LanguageCatalog English =
        Catalog("en", "English", ("Settings.Title", "Settings"), ("Status.Active", "active"));

    private static readonly LanguageCatalog German =
        Catalog("de", "Deutsch", ("Settings.Title", "Einstellungen"), ("Status.Active", ""));

    private void WriteUserFile(string fileName, string json) =>
        File.WriteAllText(Path.Combine(_langDir, fileName), json);

    [Fact]
    public void Resolve_ActiveCulture_ReturnsTranslation()
    {
        LocalizationData data = new LocalizationLoader([English, German]).Load(null);

        Assert.Equal("Einstellungen", data.Resolve("de", "Settings.Title"));
    }

    [Fact]
    public void Resolve_EmptyValue_FallsBackToEnglish()
    {
        LocalizationData data = new LocalizationLoader([English, German]).Load(null);

        Assert.Equal("active", data.Resolve("de", "Status.Active"));
    }

    [Fact]
    public void Resolve_UnknownKey_ReturnsKey()
    {
        LocalizationData data = new LocalizationLoader([English, German]).Load(null);

        Assert.Equal("Does.Not.Exist", data.Resolve("de", "Does.Not.Exist"));
    }

    [Fact]
    public void Load_UserFile_AddsNewLanguageWithCompleteness()
    {
        WriteUserFile("fr.json", """
            { "meta": { "culture": "fr", "name": "Français" },
              "strings": { "Settings.Title": "Paramètres" } }
            """);

        LocalizationData data = new LocalizationLoader([English, German]).Load(_langDir);
        LanguageInfo french = data.Languages.Single(l => l.Culture == "fr");

        Assert.Equal("Français", french.DisplayName);
        Assert.Equal(0.5, french.Completeness);
        Assert.Equal("Paramètres", data.Resolve("fr", "Settings.Title"));
    }

    [Fact]
    public void Load_UserFile_OverridesSingleBuiltInString()
    {
        WriteUserFile("de-fix.json", """
            { "meta": { "culture": "DE" }, "strings": { "Status.Active": "läuft", "Settings.Title": "" } }
            """);

        LocalizationData data = new LocalizationLoader([English, German]).Load(_langDir);

        Assert.Equal("läuft", data.Resolve("de", "Status.Active"));
        // An empty user value must not wipe out the built-in translation
        Assert.Equal("Einstellungen", data.Resolve("de", "Settings.Title"));
    }

    [Fact]
    public void Load_BrokenOrCultureLessFiles_AreSkippedWithWarning()
    {
        WriteUserFile("broken.json", "{ not json");
        WriteUserFile("noculture.json", """{ "strings": { "Settings.Title": "x" } }""");

        LocalizationData data = new LocalizationLoader([English, German]).Load(_langDir);

        Assert.Equal(2, data.Warnings.Count);
        Assert.Equal(["de", "en"], data.Languages.Select(l => l.Culture).Order());
    }

    [Fact]
    public void CreateTemplateJson_ContainsAllKeysAndTargetCulture()
    {
        string json = LocalizationCatalogSerializer.CreateTemplateJson(English, "fr", "1.0.0");

        Assert.True(LocalizationCatalogSerializer.TryParse(json, false, null, out LanguageCatalog? parsed, out _));
        Assert.Equal("fr", parsed!.Meta.Culture);
        Assert.Equal(English.Strings.Keys.Order(), parsed.Strings.Keys.Order());
    }

    [Theory]
    [InlineData("English", "en", true)]
    [InlineData("German", "de", true)]
    [InlineData("fr", "fr", false)]
    [InlineData("", "", false)]
    public void MigrateLegacyLanguage_MapsOldEnumValues(string stored, string expected, bool migrated)
    {
        var settings = new WidgetSettings { Language = stored };

        Assert.Equal(migrated, settings.MigrateLegacyLanguage());
        Assert.Equal(expected, settings.Language);
    }

    [Fact]
    public void BuiltInCatalogs_EnglishAndGerman_HaveSameKeys()
    {
        IReadOnlyList<LanguageCatalog> builtIns = BuiltInCatalogProvider.Load();
        LanguageCatalog en = builtIns.Single(c => c.Meta.Culture == "en");
        LanguageCatalog de = builtIns.Single(c => c.Meta.Culture == "de");

        Assert.Equal(en.Strings.Keys.Order(), de.Strings.Keys.Order());
        Assert.All(de.Strings, kv => Assert.False(string.IsNullOrEmpty(kv.Value), kv.Key));
    }

    [Fact]
    public void BuiltInCatalogs_PlaceholdersMatchAcrossLanguages()
    {
        IReadOnlyList<LanguageCatalog> builtIns = BuiltInCatalogProvider.Load();
        LanguageCatalog en = builtIns.Single(c => c.Meta.Culture == "en");
        LanguageCatalog de = builtIns.Single(c => c.Meta.Culture == "de");

        // Placeholder indices must match, otherwise string.Format throws at runtime or a value is missing
        foreach ((string key, string value) in en.Strings)
        {
            Assert.Equal(PlaceholderIndices(value), PlaceholderIndices(de.Strings[key]));
        }
    }

    private static string[] PlaceholderIndices(string text) =>
        [.. PlaceholderRegex().Matches(text).Select(m => m.Groups[1].Value).Distinct().Order()];

    [GeneratedRegex(@"\{(\d+)(?:[:,][^}]*)?\}")]
    private static partial Regex PlaceholderRegex();
}
