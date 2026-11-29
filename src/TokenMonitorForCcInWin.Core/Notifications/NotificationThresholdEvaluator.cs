using TokenMonitorForCcInWin.Core.Models;

namespace TokenMonitorForCcInWin.Core.Notifications;

/// <summary>
/// Detects when configured utilization thresholds are exceeded per limit and creates
/// notifications from that. Stateful: each limit and threshold is notified only once,
/// until utilization drops below it again or the window resets. This way a refresh
/// only produces a message when a threshold has newly been exceeded.
/// </summary>
public sealed class NotificationThresholdEvaluator
{
    private readonly Dictionary<string, LimitState> _states = new();

    /// <summary>
    /// Evaluates all available limits against the thresholds and returns the notifications that are
    /// newly due. Per limit, at most the highest newly exceeded threshold is reported.
    /// </summary>
    public IReadOnlyList<NotificationEvent> Evaluate(
        UsageStats stats,
        IReadOnlyCollection<int> thresholds,
        string sessionLabel = "Session",
        string weeklyLabel = "Woche",
        string weeklySonnetLabel = "Woche (Sonnet)")
    {
        var events = new List<NotificationEvent>();
        EvaluateLimit(events, sessionLabel, stats.Session, thresholds);
        EvaluateLimit(events, weeklyLabel, stats.Weekly, thresholds);
        EvaluateLimit(events, weeklySonnetLabel, stats.WeeklySonnet, thresholds);
        return events;
    }

    /// <summary>
    /// Evaluates a single limit and adds a notification if needed.
    /// </summary>
    private void EvaluateLimit(List<NotificationEvent> events, string label, BurnMetrics? metrics, IReadOnlyCollection<int> thresholds)
    {
        if (metrics is null)
        {
            return;
        }

        LimitState state = GetOrCreateState(label);

        // New window cycle (different reset time) -> previous notifications no longer apply
        if (state.ResetsAt != metrics.ResetsAt)
        {
            state.Triggered.Clear();
            state.ResetsAt = metrics.ResetsAt;
        }

        double utilization = metrics.Utilization;

        // Re-arm thresholds once the current utilization is below them
        foreach (int threshold in thresholds)
        {
            if (utilization < threshold)
            {
                state.Triggered.Remove(threshold);
            }
        }

        int? highestNew = HighestNewThreshold(state, thresholds, utilization);
        if (highestNew is not int reached)
        {
            return;
        }

        events.Add(new NotificationEvent(label, reached, utilization));

        // Mark all thresholds reached now as notified, so lower ones do not fire afterwards
        foreach (int threshold in thresholds)
        {
            if (utilization >= threshold)
            {
                state.Triggered.Add(threshold);
            }
        }
    }

    /// <summary>
    /// Finds the highest threshold that is reached but not yet notified, or null.
    /// </summary>
    private static int? HighestNewThreshold(LimitState state, IReadOnlyCollection<int> thresholds, double utilization)
    {
        int? highest = null;
        foreach (int threshold in thresholds)
        {
            bool reachedNow = utilization >= threshold && !state.Triggered.Contains(threshold);
            if (reachedNow && (highest is null || threshold > highest))
            {
                highest = threshold;
            }
        }

        return highest;
    }

    /// <summary>
    /// Returns the stored state of a limit, or creates it.
    /// </summary>
    private LimitState GetOrCreateState(string label)
    {
        if (!_states.TryGetValue(label, out LimitState? state))
        {
            state = new LimitState();
            _states[label] = state;
        }

        return state;
    }

    /// <summary>
    /// Remembers the current reset time and the already notified thresholds for each limit.
    /// </summary>
    private sealed class LimitState
    {
        public DateTimeOffset? ResetsAt { get; set; }

        public HashSet<int> Triggered { get; } = new();
    }
}
