using System.Windows;
using System.Windows.Input;

namespace TokenMonitorForCcInWin.App;

/// <summary>
/// Simple, theme-aware input dialog for a single line of text (e.g. the culture code of a new
/// language template). Matches the GroupNameDialog of the VSCode Workspace Switcher.
/// </summary>
public partial class TextPromptDialog : Window
{
    private TextPromptDialog()
    {
        InitializeComponent();
    }

    /// <summary>
    /// Shows the dialog modally over <paramref name="owner"/> and returns the trimmed text, or null if
    /// canceled or the input is empty. <paramref name="prompt"/> is the label for the field.
    /// </summary>
    public static string? Ask(Window owner, string prompt, string initial = "")
    {
        var dialog = new TextPromptDialog { Owner = owner };
        dialog.PromptText.Text = prompt;
        dialog.InputBox.Text = initial;
        dialog.Loaded += (_, _) =>
        {
            dialog.InputBox.Focus();
            dialog.InputBox.SelectAll();
        };

        bool confirmed = dialog.ShowDialog() == true;
        string text = dialog.InputBox.Text.Trim();
        return confirmed && text.Length > 0 ? text : null;
    }

    private void OnInputKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            DialogResult = true;
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            DialogResult = false;
            e.Handled = true;
        }
    }

    private void OnOk(object sender, RoutedEventArgs e) => DialogResult = true;

    private void OnCancel(object sender, RoutedEventArgs e) => DialogResult = false;
}
