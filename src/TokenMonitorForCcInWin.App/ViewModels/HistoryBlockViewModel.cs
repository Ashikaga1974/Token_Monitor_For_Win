using TokenMonitorForCcInWin.App.Mvvm;
using TokenMonitorForCcInWin.Core.Models;

namespace TokenMonitorForCcInWin.App.ViewModels;

/// <summary>
/// One bar in the week grid: a session, or its part on one day if it runs across midnight.
/// </summary>
public sealed class HistoryBlockViewModel : ObservableObject
{
    private bool _isSelected;

    internal HistoryBlockViewModel(
        HistorySegment segment, bool isAtLimit, TimeZoneInfo timeZone, Action<SessionHistoryEntry> toggleSelection)
    {
        Segment = segment;
        IsAtLimit = isAtLimit;
        PeakText = HistoryFormatter.Percent(segment.Session.PeakPercent);
        WeeklyText = HistoryFormatter.WeeklyShort(segment.Session);
        Description = HistoryFormatter.Describe(segment.Session, isAtLimit, timeZone);
        SelectCommand = new RelayCommand(() => toggleSelection(segment.Session));
    }

    /// <summary>Session and position within the day.</summary>
    public HistorySegment Segment { get; }

    /// <summary>Whether the session reached the warning threshold.</summary>
    public bool IsAtLimit { get; }

    /// <summary>Peak usage as text. The view adds the warning sign separately.</summary>
    public string PeakText { get; }

    /// <summary>Share of the weekly limit as short text.</summary>
    public string WeeklyText { get; }

    /// <summary>Full description for tooltip and screen reader.</summary>
    public string Description { get; }

    /// <summary>Selects the session, or clears the selection if it is already selected.</summary>
    public RelayCommand SelectCommand { get; }

    /// <summary>Whether the detail curve of this session is shown.</summary>
    public bool IsSelected
    {
        get => _isSelected;
        internal set => SetProperty(ref _isSelected, value);
    }
}

/// <summary>
/// One day row in the week grid.
/// </summary>
/// <param name="Label">Short day label, e.g. "Mon 21".</param>
/// <param name="Blocks">Sessions of the day.</param>
public sealed record HistoryDayRow(string Label, IReadOnlyList<HistoryBlockViewModel> Blocks);
