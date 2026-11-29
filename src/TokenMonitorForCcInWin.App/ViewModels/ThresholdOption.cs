using TokenMonitorForCcInWin.App.Localization;
using TokenMonitorForCcInWin.App.Mvvm;

namespace TokenMonitorForCcInWin.App.ViewModels;

/// <summary>
/// A notification threshold that can be checked in the settings dialog. Toggling it calls the
/// matching app callback so the existing sort and save logic applies.
/// </summary>
public sealed class ThresholdOption : ObservableObject
{
    private readonly Action<int, bool> _onToggled;
    private bool _isActive;

    // Suppresses the callback while the check mark is loaded from the settings or reset.
    private bool _suppress;

    /// <summary>Creates the option for a threshold (in percent).</summary>
    public ThresholdOption(int percent, Action<int, bool> onToggled)
    {
        Percent = percent;
        _onToggled = onToggled;
    }

    /// <summary>Threshold in percent.</summary>
    public int Percent { get; }

    /// <summary>Checkbox label (e.g. "80 %").</summary>
    public string Label => Loc.T("Threshold.Label", Percent);

    /// <summary>Whether the threshold is active. A change by the user is applied right away.</summary>
    public bool IsActive
    {
        get => _isActive;
        set
        {
            if (SetProperty(ref _isActive, value) && !_suppress)
            {
                _onToggled(Percent, value);
            }
        }
    }

    /// <summary>Raises a change notification for the label after a language switch.</summary>
    public void RefreshLabel() => OnPropertyChanged(nameof(Label));

    /// <summary>Sets the check mark without the toggle callback (for loading and reset).</summary>
    public void SetWithoutCallback(bool active)
    {
        _suppress = true;
        IsActive = active;
        _suppress = false;
    }
}
