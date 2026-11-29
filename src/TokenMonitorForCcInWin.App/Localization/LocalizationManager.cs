using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using TokenMonitorForCcInWin.App.Mvvm;
using TokenMonitorForCcInWin.Core.Configuration;
using TokenMonitorForCcInWin.Core.Localization;

namespace TokenMonitorForCcInWin.App.Localization;

/// <summary>
/// Central access to the UI translations. Loads built-in and external catalogs, holds the active
/// language and offers an indexer that XAML binds to via <see cref="TExtension"/>. On a language
/// change or reload, the indexer change is raised so all bound texts update live (like the theme
/// switch, without a restart).
/// </summary>
public sealed class LocalizationManager : ObservableObject
{
    // WPF listens for this special property name to update indexer bindings ({Binding [Key]}).
    private const string IndexerName = "Item[]";

    private static readonly LocalizationManager _instance = new();

    private readonly string _userLangDir;
    private IReadOnlyList<LanguageCatalog> _builtIns = [];
    private LocalizationData _data = new(
        new Dictionary<string, LanguageCatalog>(), [], "en", []);
    private CultureInfo _formatCulture = CultureInfo.InvariantCulture;

    private LocalizationManager()
    {
        _userLangDir = ClaudePaths.LanguageDir;
    }

    /// <summary>The process-wide instance (bound from XAML).</summary>
    public static LocalizationManager Instance => _instance;

    /// <summary>Raised after a language change so that code without bindings can update too.</summary>
    public event EventHandler? CultureChanged;

    /// <summary>Active language code (lowercase), e.g. "de".</summary>
    public string ActiveCulture { get; private set; } = "en";

    /// <summary>Languages available for selection (built-in and added by the user).</summary>
    public IReadOnlyList<LanguageInfo> Languages => _data.Languages;

    /// <summary>Non-fatal problems while loading external files.</summary>
    public IReadOnlyList<string> Warnings => _data.Warnings;

    /// <summary>Binding entry point: returns the translated value of a key (with fallback chain).</summary>
    public string this[string key] => _data.Resolve(ActiveCulture, key);

    /// <summary>
    /// Loads the catalogs and picks the start language. Call once before creating windows (like
    /// ThemeManager.Initialize) so bindings resolve right away.
    /// </summary>
    public void Initialize(string? preferredCulture)
    {
        _builtIns = BuiltInCatalogProvider.Load();
        ReloadData();
        ApplyCulture(ResolveInitialCulture(preferredCulture));
    }

    /// <summary>Translates a key and, if arguments are given, formats it in the active culture.</summary>
    public string Translate(string key, params object[] args)
    {
        string value = _data.Resolve(ActiveCulture, key);
        return args.Length == 0 ? value : string.Format(_formatCulture, value, args);
    }

    /// <summary>Switches the active language and updates all bound texts. Does nothing for an unknown language.</summary>
    public void SetCulture(string? culture)
    {
        if (string.IsNullOrWhiteSpace(culture))
        {
            return;
        }

        string normalized = LocalizationData.Normalize(culture);
        if (normalized == ActiveCulture || !_data.HasCulture(normalized))
        {
            return;
        }

        ApplyCulture(normalized);
        RaiseLanguageRefreshed();
    }

    /// <summary>Reads the external language folder again (after the user has edited or added a file).</summary>
    public void Reload()
    {
        ReloadData();

        // The active language may be gone (file deleted) -> fall back.
        if (!_data.HasCulture(ActiveCulture))
        {
            ApplyCulture(_data.HasCulture("en") ? "en" : ActiveCulture);
        }

        RaiseLanguageRefreshed();
    }

    /// <summary>
    /// Writes a template file for a new language to the language folder (contains all keys,
    /// with English values as context) and returns its path.
    /// </summary>
    public string CreateTemplate(string targetCulture)
    {
        Directory.CreateDirectory(_userLangDir);

        LanguageCatalog baseCatalog =
            _builtIns.FirstOrDefault(c => LocalizationData.Normalize(c.Meta.Culture) == "en")
            ?? _builtIns.FirstOrDefault()
            ?? new LanguageCatalog(new LanguageMeta(), new Dictionary<string, string>(), true, null);

        string json = LocalizationCatalogSerializer.CreateTemplateJson(baseCatalog, targetCulture, AppVersion());
        string safeCulture = MakeFileNameSafe(targetCulture);
        string path = Path.Combine(_userLangDir, $"template.{safeCulture}.json");
        File.WriteAllText(path, json);
        return path;
    }

    /// <summary>Opens the language folder in Explorer (creates it if needed).</summary>
    public string OpenUserLanguageFolder()
    {
        Directory.CreateDirectory(_userLangDir);
        Process.Start(new ProcessStartInfo(_userLangDir) { UseShellExecute = true });
        return _userLangDir;
    }

    private void ReloadData() => _data = new LocalizationLoader(_builtIns).Load(_userLangDir);

    /// <summary>
    /// Sets the active language along with the format culture. The thread culture is switched too,
    /// because date and number formatting in code (e.g. reset time, percentages) relies on CurrentCulture.
    /// </summary>
    private void ApplyCulture(string culture)
    {
        ActiveCulture = culture;
        _formatCulture = ResolveFormatCulture(culture);

        CultureInfo.DefaultThreadCurrentCulture = _formatCulture;
        CultureInfo.DefaultThreadCurrentUICulture = _formatCulture;
        CultureInfo.CurrentCulture = _formatCulture;
        CultureInfo.CurrentUICulture = _formatCulture;
    }

    private void RaiseLanguageRefreshed()
    {
        OnPropertyChanged(IndexerName);
        OnPropertyChanged(nameof(ActiveCulture));
        CultureChanged?.Invoke(this, EventArgs.Empty);
    }

    // Preferred language if available, otherwise the Windows UI language, otherwise the fallback.
    private string ResolveInitialCulture(string? preferred)
    {
        if (!string.IsNullOrWhiteSpace(preferred) && _data.HasCulture(preferred))
        {
            return LocalizationData.Normalize(preferred);
        }

        string osCulture = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        if (_data.HasCulture(osCulture))
        {
            return LocalizationData.Normalize(osCulture);
        }

        return _data.FallbackCulture;
    }

    private static CultureInfo ResolveFormatCulture(string culture)
    {
        try
        {
            return CultureInfo.GetCultureInfo(culture);
        }
        catch (CultureNotFoundException)
        {
            return CultureInfo.InvariantCulture;
        }
    }

    private static string AppVersion() =>
        Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? string.Empty;

    private static string MakeFileNameSafe(string value)
    {
        char[] invalid = Path.GetInvalidFileNameChars();
        return new string(value.Select(c => invalid.Contains(c) ? '_' : c).ToArray());
    }
}
