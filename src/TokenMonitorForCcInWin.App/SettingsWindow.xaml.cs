using System.Windows;
using TokenMonitorForCcInWin.App.Localization;
using TokenMonitorForCcInWin.App.ViewModels;

namespace TokenMonitorForCcInWin.App;

/// <summary>
/// Settings dialog. Opens to the left of the widget window (with a fixed gap) and stays tied to its
/// position: when the widget moves or changes size, the dialog follows. If there is no room on the left,
/// it moves to the right side of the widget.
/// </summary>
public partial class SettingsWindow : Window
{
    /// <summary>Gap between the dialog and the widget window.</summary>
    private const double Gap = 10;

    private readonly Window _owner;

    /// <summary>Creates the dialog with its view model and ties it to the widget window.</summary>
    public SettingsWindow(SettingsViewModel viewModel, Window owner)
    {
        _owner = owner;

        InitializeComponent();
        DataContext = viewModel;
        Owner = owner;

        Loaded += (_, _) => PositionNextToOwner();

        _owner.LocationChanged += OnOwnerChanged;
        _owner.SizeChanged += OnOwnerChanged;
        // Own size change (e.g. longer texts after a language change) -> reposition,
        // so the dialog grows upwards instead of downwards.
        SizeChanged += OnOwnerChanged;
        Closed += OnClosed;
    }

    private void OnOwnerChanged(object? sender, EventArgs e) => PositionNextToOwner();

    /// <summary>
    /// Places the dialog to the left of the widget (bottom edges aligned). If there is not enough room on the
    /// left, it goes to the right. Like the widget, the dialog is anchored at the bottom and grows upwards.
    /// Vertically it is clamped to the work area so it does not stick out past the edges.
    /// </summary>
    private void PositionNextToOwner()
    {
        if (ActualWidth <= 0)
        {
            return;
        }

        Rect workArea = SystemParameters.WorkArea;

        double left = _owner.Left - ActualWidth - Gap;
        if (left < workArea.Left)
        {
            // No room on the left -> place it to the right of the widget.
            left = _owner.Left + _owner.ActualWidth + Gap;
        }

        // Align the bottom edge with the widget's bottom edge -> it grows upwards.
        double ownerBottom = _owner.Top + _owner.ActualHeight;
        double top = ownerBottom - ActualHeight;

        // Not past the bottom edge ...
        if (top + ActualHeight > workArea.Bottom)
        {
            top = workArea.Bottom - ActualHeight;
        }

        Left = left;
        // ... and not past the top edge.
        Top = Math.Max(top, workArea.Top);
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        _owner.LocationChanged -= OnOwnerChanged;
        _owner.SizeChanged -= OnOwnerChanged;
        SizeChanged -= OnOwnerChanged;
        (DataContext as SettingsViewModel)?.Detach();
    }

    private void OnClose(object sender, RoutedEventArgs e) => Close();

    // Every change is already applied and saved right away. The button only closes (like in the Workspacer)
    private void OnSaveAndClose(object sender, RoutedEventArgs e) => Close();

    /// <summary>Opens the language folder in Explorer.</summary>
    private void OnOpenLanguageFolder(object sender, RoutedEventArgs e) =>
        LocalizationManager.Instance.OpenUserLanguageFolder();

    /// <summary>
    /// Asks for a culture code, writes a template for it (English texts as context), reloads the
    /// language list and opens the folder so the file can be edited right away.
    /// </summary>
    private void OnCreateLanguageTemplate(object sender, RoutedEventArgs e)
    {
        string? culture = TextPromptDialog.Ask(this, Loc.T("Dialog.Language.TemplatePrompt"));
        if (string.IsNullOrWhiteSpace(culture))
        {
            return;
        }

        LocalizationManager.Instance.CreateTemplate(culture.Trim());
        (DataContext as SettingsViewModel)?.ReloadLanguages();
        LocalizationManager.Instance.OpenUserLanguageFolder();
    }

    /// <summary>Re-reads the language folder (after a file was edited or added).</summary>
    private void OnReloadLanguages(object sender, RoutedEventArgs e) =>
        (DataContext as SettingsViewModel)?.ReloadLanguages();
}
