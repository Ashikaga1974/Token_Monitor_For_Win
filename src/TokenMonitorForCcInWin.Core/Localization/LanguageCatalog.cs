namespace TokenMonitorForCcInWin.Core.Localization;

/// <summary>
/// A parsed language catalog: metadata plus key/text pairs. Immutable once built, so the
/// active catalog cannot be changed by accident while it provides the UI language.
/// </summary>
public sealed class LanguageCatalog
{
    public LanguageCatalog(
        LanguageMeta meta,
        IReadOnlyDictionary<string, string> strings,
        bool isBuiltIn,
        string? sourcePath)
    {
        Meta = meta;
        Strings = strings;
        IsBuiltIn = isBuiltIn;
        SourcePath = sourcePath;
    }

    /// <summary>Metadata (language code, name, author, app version).</summary>
    public LanguageMeta Meta { get; }

    /// <summary>Translation keys mapped to localized texts.</summary>
    public IReadOnlyDictionary<string, string> Strings { get; }

    /// <summary>True for a catalog shipped with the app (embedded resource).</summary>
    public bool IsBuiltIn { get; }

    /// <summary>File path of an external catalog, null for a built-in one.</summary>
    public string? SourcePath { get; }
}
