using System.Globalization;
using System.Text.RegularExpressions;

namespace TokenMonitorForCcInWin.Core.Calculation;

/// <summary>
/// Formats model IDs (e.g. claude-sonnet-5-5) into readable display names.
/// Originally a port of format_model_display_name from backend/cli.py. Instead of a fixed
/// list of known models, the ID is split generically so new models show up correctly
/// without code changes.
/// </summary>
public static partial class ModelNameFormatter
{
    /// <summary>
    /// Turns a model ID into a readable display name: name parts are capitalized and
    /// numeric parts are joined with dots as the version. This works whether the version comes
    /// before the name (claude-3-5-sonnet) or after it (claude-opus-5-5).
    /// </summary>
    public static string FormatDisplayName(string? modelId)
    {
        if (string.IsNullOrWhiteSpace(modelId))
        {
            return string.Empty;
        }

        string clean = Normalize(modelId);
        string[] parts = clean.Split('-', StringSplitOptions.RemoveEmptyEntries);

        string name = string.Join(" ", parts.Where(p => !IsNumeric(p)).Select(Capitalize));
        string version = string.Join(".", parts.Where(IsNumeric));

        if (name.Length == 0)
        {
            return version;
        }

        return version.Length == 0 ? name : $"{name} {version}";
    }

    /// <summary>
    /// Removes the "claude-" prefix, a context suffix like "[1m]" and a trailing date (8 digits).
    /// </summary>
    private static string Normalize(string modelId)
    {
        string clean = modelId.Trim().ToLowerInvariant();
        clean = BracketSuffixRegex().Replace(clean, string.Empty);

        if (clean.StartsWith("claude-", StringComparison.Ordinal))
        {
            clean = clean[7..];
        }

        return DateSuffixRegex().Replace(clean, string.Empty);
    }

    private static bool IsNumeric(string part) => part.All(char.IsAsciiDigit);

    private static string Capitalize(string part) =>
        part.Length == 0 ? part : char.ToUpper(part[0], CultureInfo.InvariantCulture) + part[1..];

    [GeneratedRegex(@"-\d{8}$")]
    private static partial Regex DateSuffixRegex();

    [GeneratedRegex(@"\[[^\]]*\]$")]
    private static partial Regex BracketSuffixRegex();
}
