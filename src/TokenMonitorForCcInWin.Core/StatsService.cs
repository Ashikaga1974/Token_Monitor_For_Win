using System.Text.Json;
using Microsoft.Extensions.Logging;
using TokenMonitorForCcInWin.Core.Api;
using TokenMonitorForCcInWin.Core.Calculation;
using TokenMonitorForCcInWin.Core.Configuration;
using TokenMonitorForCcInWin.Core.Models;
using TokenMonitorForCcInWin.Core.Process;
using TokenMonitorForCcInWin.Core.Storage;

namespace TokenMonitorForCcInWin.Core;

/// <summary>
/// Brings together the API query, snapshot storage and metric calculation.
/// Port of refresh_and_compute_stats and get_current_model from backend/cli.py.
/// </summary>
public sealed class StatsService
{
    private const int ApiMinIntervalSeconds = 180; // 3 minutes minimum interval to guard against rate limits
    private const double SessionWindowHours = 5.0;
    private const double WeeklyWindowHours = 168.0;
    private const int ChartLookbackDays = 31; // covers the 1M lookback chart
    private const int HistoryRetentionDays = 60; // reach of the session history; older snapshots are pruned

    private readonly ISnapshotStore _store;
    private readonly IUsageClient _usageClient;
    private readonly IClaudeProcessDetector _processDetector;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<StatsService> _logger;

    /// <summary>
    /// Creates the service with all dependencies.
    /// </summary>
    public StatsService(
        ISnapshotStore store,
        IUsageClient usageClient,
        IClaudeProcessDetector processDetector,
        TimeProvider? timeProvider = null,
        ILogger<StatsService>? logger = null)
    {
        _store = store;
        _usageClient = usageClient;
        _processDetector = processDetector;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _logger = logger ?? Microsoft.Extensions.Logging.Abstractions.NullLogger<StatsService>.Instance;
    }

    /// <summary>
    /// Fetches live data (when it makes sense), stores a snapshot and calculates the current metrics.
    /// </summary>
    public async Task<UsageStats> RefreshAndComputeAsync(bool force = false, CancellationToken cancellationToken = default)
    {
        DateTimeOffset now = _timeProvider.GetUtcNow();
        bool isActive = _processDetector.IsClaudeProcessRunning();
        int sessionCount = _processDetector.CountActiveSessions();

        SnapshotRecord? latest = _store.GetLatestSnapshot();
        bool minIntervalPassed = latest is null
            || (now - latest.Timestamp).TotalSeconds >= ApiMinIntervalSeconds;

        UsageApiResponse? apiResponse = await TryFetchAsync(isActive, minIntervalPassed, force, cancellationToken)
            .ConfigureAwait(false);

        // Load history: 31 days, so the 1M lookback chart also has the full history
        DateTimeOffset historyStart = now.AddDays(-ChartLookbackDays);
        List<SnapshotRecord> records = _store.GetSnapshotsSince(historyStart).ToList();

        double? fhUtil;
        DateTimeOffset? fhResets;
        double? sdUtil;
        DateTimeOffset? sdResets;
        double? sonnetUtil;
        DateTimeOffset? sonnetResets;

        if (apiResponse is not null)
        {
            (fhUtil, fhResets) = NormalizeLimit(apiResponse.FiveHour);
            (sdUtil, sdResets) = NormalizeLimit(apiResponse.SevenDay);
            (sonnetUtil, sonnetResets) = NormalizeLimit(apiResponse.SevenDaySonnet);

            var snapshot = new SnapshotRecord
            {
                Timestamp = now,
                FiveHourUtilization = fhUtil,
                FiveHourResetsAt = fhResets,
                SevenDayAllUtilization = sdUtil,
                SevenDayAllResetsAt = sdResets,
                SevenDaySonnetUtilization = sonnetUtil,
                SevenDaySonnetResetsAt = sonnetResets,
                RawResponse = apiResponse.RawJson,
            };
            _store.InsertSnapshot(snapshot);
            records.Add(snapshot);

            // Pruning only runs on a fresh insert (at most every 3 minutes), so it adds no cost to
            // idle refreshes; the timestamp index keeps the DELETE cheap
            PruneHistory(now.AddDays(-HistoryRetentionDays));
        }
        else
        {
            if (records.Count == 0)
            {
                return new UsageStats
                {
                    Timestamp = now,
                    IsActive = isActive,
                    ActiveSessionCount = sessionCount,
                    IsRateLimited = _usageClient.IsRateLimited,
                    RateLimitRemainingSeconds = _usageClient.RateLimitRemainingSeconds,
                    Error = "Keine Daten verfügbar",
                };
            }

            SnapshotRecord last = records[^1];
            fhUtil = last.FiveHourUtilization;
            fhResets = last.FiveHourResetsAt;
            sdUtil = last.SevenDayAllUtilization;
            sdResets = last.SevenDayAllResetsAt;
            sonnetUtil = last.SevenDaySonnetUtilization;
            sonnetResets = last.SevenDaySonnetResetsAt;

            // A reset time that has already passed means the window was reset, regardless of the
            // active status. Without fresh API data (minimum interval/rate limit) the old utilization
            // (e.g. 100 %) would otherwise still be shown, even though the reset has already happened.
            if (IsExpired(fhResets, now))
            {
                fhUtil = 0.0;
                fhResets = null;
            }

            if (IsExpired(sdResets, now))
            {
                sdUtil = 0.0;
                sdResets = null;
            }

            if (IsExpired(sonnetResets, now))
            {
                sonnetUtil = 0.0;
                sonnetResets = null;
            }
        }

        BurnMetrics session = fhResets is not null
            ? UsageCalculator.CalculateBurnMetrics(records, LimitType.Session, fhResets.Value, SessionWindowHours, fhUtil ?? 0.0, now, isActive)
            : BuildIdleSessionMetrics(fhUtil, isActive);

        BurnMetrics? weekly = sdResets is not null
            ? UsageCalculator.CalculateBurnMetrics(records, LimitType.Weekly, sdResets.Value, WeeklyWindowHours, sdUtil ?? 0.0, now, isActive)
            : null;

        BurnMetrics? weeklySonnet = sonnetResets is not null
            ? UsageCalculator.CalculateBurnMetrics(records, LimitType.WeeklySonnet, sonnetResets.Value, WeeklyWindowHours, sonnetUtil ?? 0.0, now, isActive)
            : null;

        IReadOnlyList<ModelUsage> models = ModelUsageAggregator.Aggregate(SessionModelReader.ReadActiveModelIds(ClaudePaths.ConfigDir));

        // The global lookup scans all transcripts, so it only runs if no instance could be mapped
        ModelInfo? model = models.Count > 0 ? models[0].Model : ResolveCurrentModel(records);

        return new UsageStats
        {
            Timestamp = now,
            IsActive = isActive,
            ActiveSessionCount = sessionCount,
            IsRateLimited = _usageClient.IsRateLimited,
            RateLimitRemainingSeconds = _usageClient.RateLimitRemainingSeconds,
            Model = model,
            Models = models,
            Session = session,
            Weekly = weekly,
            WeeklySonnet = weeklySonnet,
        };
    }

    /// <summary>
    /// Queries the API only if Claude is active and the minimum interval has passed, or on a forced refresh.
    /// </summary>
    private async Task<UsageApiResponse?> TryFetchAsync(bool isActive, bool minIntervalPassed, bool force, CancellationToken cancellationToken)
    {
        bool shouldFetch = (isActive && minIntervalPassed) || force;
        if (!shouldFetch)
        {
            return null;
        }

        if (force)
        {
            _usageClient.ResetRateLimit();
        }

        if (_usageClient.IsRateLimited)
        {
            _logger.LogInformation("API-Abfrage pausiert: Rate-Limit-Backoff aktiv.");
            return null;
        }

        try
        {
            return await _usageClient.FetchUsageAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (RateLimitedException)
        {
            // Backoff is already set in the client, fall back to stored data
            return null;
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "API-Anfrage fehlgeschlagen.");
            return null;
        }
    }

    /// <summary>
    /// Returns all recorded 5-hour sessions within the retention window, oldest first.
    /// </summary>
    public IReadOnlyList<SessionHistoryEntry> GetSessionHistory() =>
        SessionHistoryBuilder.Build(_store.GetSessionSnapshots(), _timeProvider.GetUtcNow());

    /// <summary>
    /// Prunes snapshots outside the retention window and shrinks the database file.
    /// Intended to run once at startup, before the first refresh.
    /// </summary>
    public void CompactHistory()
    {
        PruneHistory(_timeProvider.GetUtcNow().AddDays(-HistoryRetentionDays));

        try
        {
            _store.Vacuum();
        }
        catch (Microsoft.Data.Sqlite.SqliteException ex)
        {
            // DB locked (e.g. second instance) -> skip, the next start tries again
            _logger.LogWarning(ex, "VACUUM der History-DB fehlgeschlagen.");
        }
    }

    /// <summary>
    /// Deletes snapshots outside the retention window. A failure must not break the refresh.
    /// </summary>
    private void PruneHistory(DateTimeOffset cutoff)
    {
        try
        {
            int deleted = _store.DeleteSnapshotsBefore(cutoff);
            if (deleted > 0)
            {
                _logger.LogInformation("{Count} Snapshots älter als {Days} Tage gelöscht.", deleted, HistoryRetentionDays);
            }
        }
        catch (Microsoft.Data.Sqlite.SqliteException ex)
        {
            // DB locked/damaged -> try again on the next insert
            _logger.LogWarning(ex, "History-Pruning fehlgeschlagen.");
        }
    }

    /// <summary>
    /// Normalizes an API limit block into a fraction (0 to 1). The usage API returns
    /// <c>utilization</c> on the percent scale (0 to 100, confirmed by the parallel
    /// <c>limits[].percent</c> field), so it is always divided by 100. An earlier heuristic
    /// ("only values > 1 are percent") wrongly read values of 0 to 1 % as a fraction and inflated them
    /// up to 100 % (e.g. 1 % right after a 7-day reset was shown as 100 %).
    /// </summary>
    private static (double? Utilization, DateTimeOffset? ResetsAt) NormalizeLimit(UsageLimitDto? limit)
    {
        if (limit is null)
        {
            return (null, null);
        }

        double? utilization = limit.Utilization is { } u ? u / 100.0 : null;

        return (utilization, limit.ResetsAt);
    }

    /// <summary>
    /// Metrics for an inactive or not yet started 5h window (0 % utilization).
    /// </summary>
    private static BurnMetrics BuildIdleSessionMetrics(double? fhUtil, bool isActive)
    {
        double raw = fhUtil ?? 0.0;
        double utilPct = Math.Round(raw <= 1.0 ? raw * 100.0 : raw, 1);
        var chart = new ChartSeries
        {
            ElapsedRatio = 0.0,
            Usage = [new ChartPoint(0.0, 0.0)],
            Projection = [new ChartPoint(0.0, 0.0), new ChartPoint(1.0, 0.0)],
        };

        return new BurnMetrics
        {
            Utilization = utilPct,
            BudgetPace = 0.0,
            PaceStatus = PaceStatus.OnPace,
            BurnRatePctPerHour = 0.0,
            Trend = TrendLevel.Idle,
            IsActive = isActive,
            EstimatedMinutesTo100 = null,
            ResetsInMinutes = 0,
            ResetsAt = null,
            Hits100BeforeReset = false,
            Chart = chart,
        };
    }

    /// <summary>
    /// Determines the model currently in use from the latest snapshots, the newest session transcript
    /// or settings.json (in that order).
    /// </summary>
    private static ModelInfo? ResolveCurrentModel(IReadOnlyList<SnapshotRecord> records)
    {
        for (int i = records.Count - 1; i >= 0; i--)
        {
            string? raw = records[i].RawResponse;
            if (string.IsNullOrEmpty(raw))
            {
                continue;
            }

            ModelInfo? fromRecord = TryParseModel(raw);
            if (fromRecord is not null)
            {
                return fromRecord;
            }
        }

        string? fromTranscript = TranscriptModelReader.TryReadLatestModelId(ClaudePaths.ProjectsDir);
        if (!string.IsNullOrEmpty(fromTranscript))
        {
            return new ModelInfo(fromTranscript, ModelNameFormatter.FormatDisplayName(fromTranscript));
        }

        return TryParseModelFromSettings();
    }

    /// <summary>
    /// Tries to read a model from raw JSON text (model as an object or a string).
    /// </summary>
    private static ModelInfo? TryParseModel(string rawJson)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(rawJson);
            if (!document.RootElement.TryGetProperty("model", out JsonElement model))
            {
                return null;
            }

            if (model.ValueKind == JsonValueKind.Object)
            {
                string id = model.TryGetProperty("id", out JsonElement idEl) ? idEl.GetString() ?? string.Empty : string.Empty;
                string? displayName = model.TryGetProperty("display_name", out JsonElement dn) ? dn.GetString() : null;
                if (string.IsNullOrEmpty(displayName))
                {
                    displayName = ModelNameFormatter.FormatDisplayName(id);
                }

                if (!string.IsNullOrEmpty(id) || !string.IsNullOrEmpty(displayName))
                {
                    return new ModelInfo(id, displayName);
                }
            }
            else if (model.ValueKind == JsonValueKind.String)
            {
                string id = model.GetString()?.Trim() ?? string.Empty;
                if (!string.IsNullOrEmpty(id))
                {
                    return new ModelInfo(id, ModelNameFormatter.FormatDisplayName(id));
                }
            }
        }
        catch (JsonException)
        {
            // Not valid JSON -> no model can be determined
        }

        return null;
    }

    /// <summary>
    /// Reads the model configured in settings.json, if there is one.
    /// </summary>
    private static ModelInfo? TryParseModelFromSettings()
    {
        string settingsPath = ClaudePaths.SettingsPath;
        if (!File.Exists(settingsPath))
        {
            return null;
        }

        try
        {
            using FileStream stream = File.OpenRead(settingsPath);
            using JsonDocument document = JsonDocument.Parse(stream);
            if (document.RootElement.TryGetProperty("model", out JsonElement model)
                && model.ValueKind == JsonValueKind.String)
            {
                string id = model.GetString()?.Trim() ?? string.Empty;
                if (!string.IsNullOrEmpty(id))
                {
                    return new ModelInfo(id, ModelNameFormatter.FormatDisplayName(id));
                }
            }
        }
        catch (JsonException)
        {
            // Invalid settings.json -> no model can be determined
        }
        catch (IOException)
        {
            // File not readable -> no model can be determined
        }

        return null;
    }

    /// <summary>
    /// Whether a reset time lies in the past.
    /// </summary>
    private static bool IsExpired(DateTimeOffset? resetsAt, DateTimeOffset now) =>
        resetsAt is not null && resetsAt.Value < now;
}
