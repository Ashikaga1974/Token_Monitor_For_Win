using TokenMonitorForCcInWin.Core.Models;

namespace TokenMonitorForCcInWin.Core.Calculation;

/// <summary>
/// Groups the models of the running instances and formats them for the model badge.
/// </summary>
public static class ModelUsageAggregator
{
    private const string Separator = " · ";

    /// <summary>
    /// Counts the instances per model. Grouping uses the display name, so IDs that only differ by
    /// date or context suffix (e.g. [1m]) count as the same model. Most used model first.
    /// </summary>
    public static IReadOnlyList<ModelUsage> Aggregate(IEnumerable<string> modelIds) =>
        modelIds
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Select(id => new ModelInfo(id, ModelNameFormatter.FormatDisplayName(id)))
            .GroupBy(model => model.DisplayName, StringComparer.Ordinal)
            .Select(group => new ModelUsage(group.First(), group.Count()))
            .OrderByDescending(usage => usage.SessionCount)
            .ThenBy(usage => usage.Model.DisplayName, StringComparer.Ordinal)
            .ToList();

    /// <summary>
    /// Builds the badge text. With a single instance only the model name is shown (as before);
    /// with several instances every model gets its instance count, e.g. "Opus 4.8 ×2 · Sonnet 5.5 ×1".
    /// Without any per-instance models the fallback model is shown.
    /// </summary>
    public static string FormatBadge(IReadOnlyList<ModelUsage> models, ModelInfo? fallback)
    {
        if (models.Count == 0)
        {
            return fallback?.DisplayName ?? string.Empty;
        }

        int totalSessions = models.Sum(usage => usage.SessionCount);
        if (totalSessions == 1)
        {
            return models[0].Model.DisplayName;
        }

        return string.Join(Separator, models.Select(usage => $"{usage.Model.DisplayName} ×{usage.SessionCount}"));
    }
}
