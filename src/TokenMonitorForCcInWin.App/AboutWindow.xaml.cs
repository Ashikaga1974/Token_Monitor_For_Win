using System.Diagnostics;
using System.Windows;
using System.Windows.Navigation;
using TokenMonitorForCcInWin.App.ViewModels;

namespace TokenMonitorForCcInWin.App;

/// <summary>
/// About dialog (version, manufacturer, website, copyright). Like the settings dialog, it opens to the left
/// of the widget and stays tied to its position. If there is no room on the left, it moves to the right
/// or above the widget.
/// </summary>
public partial class AboutWindow : Window
{
    /// <summary>Gap between the dialog and the widget window.</summary>
    private const double Gap = 10;

    private readonly Window _owner;

    /// <summary>Creates the dialog with its view model and ties it to the widget window.</summary>
    public AboutWindow(AboutViewModel viewModel, Window owner)
    {
        _owner = owner;

        InitializeComponent();
        DataContext = viewModel;
        Owner = owner;

        Loaded += (_, _) => PositionNextToOwner();
        SizeChanged += (_, _) => PositionNextToOwner();

        _owner.LocationChanged += OnOwnerChanged;
        _owner.SizeChanged += OnOwnerChanged;
        Closed += OnClosed;
    }

    private void OnOwnerChanged(object? sender, EventArgs e) => PositionNextToOwner();

    /// <summary>
    /// Places the dialog to the left of the widget (top edges aligned). If there is not enough room on the left,
    /// it goes to the right. If there is no room on either side, it goes above (right-aligned). Vertically it is
    /// clamped to the work area so the dialog does not stick out past the edge.
    /// </summary>
    private void PositionNextToOwner()
    {
        if (ActualWidth <= 0)
        {
            return;
        }

        Rect workArea = SystemParameters.WorkArea;

        double left = _owner.Left - ActualWidth - Gap;
        bool beside = true;

        if (left < workArea.Left)
        {
            double rightOfOwner = _owner.Left + _owner.ActualWidth + Gap;
            if (rightOfOwner + ActualWidth <= workArea.Right)
            {
                left = rightOfOwner;
            }
            else
            {
                beside = false;
                left = _owner.Left + _owner.ActualWidth - ActualWidth;
            }
        }

        double top;
        if (beside)
        {
            top = _owner.Top;
            if (top + ActualHeight > workArea.Bottom)
            {
                top = workArea.Bottom - ActualHeight;
            }
        }
        else
        {
            top = _owner.Top - ActualHeight - Gap;
            if (top < workArea.Top)
            {
                top = _owner.Top + _owner.ActualHeight + Gap;
            }
        }

        Left = Math.Clamp(left, workArea.Left, Math.Max(workArea.Left, workArea.Right - ActualWidth));
        Top = Math.Clamp(top, workArea.Top, Math.Max(workArea.Top, workArea.Bottom - ActualHeight));
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        _owner.LocationChanged -= OnOwnerChanged;
        _owner.SizeChanged -= OnOwnerChanged;
    }

    /// <summary>Opens the website link in the default browser.</summary>
    private void OnNavigate(object sender, RequestNavigateEventArgs e)
    {
        // UseShellExecute so the URL is handed to the default browser
        Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
        e.Handled = true;
    }

    private void OnClose(object sender, RoutedEventArgs e) => Close();
}
