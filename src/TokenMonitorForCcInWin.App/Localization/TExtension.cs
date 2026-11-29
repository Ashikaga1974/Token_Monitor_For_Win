using System.Windows.Data;
using System.Windows.Markup;

namespace TokenMonitorForCcInWin.App.Localization;

/// <summary>
/// XAML markup extension for translated texts: <c>Text="{loc:T Settings.Title}"</c>. Creates a
/// one-way binding to the indexer of <see cref="LocalizationManager"/>, so the text updates on its own
/// when the language changes at runtime. The class is named <c>TExtension</c> so that XAML can refer to it
/// as <c>T</c> (WPF drops the "Extension" suffix).
/// </summary>
[MarkupExtensionReturnType(typeof(object))]
public sealed class TExtension : MarkupExtension
{
    public TExtension()
    {
    }

    public TExtension(string key)
    {
        Key = key;
    }

    /// <summary>The translation key, e.g. "Settings.Title".</summary>
    [ConstructorArgument("key")]
    public string Key { get; set; } = string.Empty;

    public override object ProvideValue(IServiceProvider serviceProvider)
    {
        // Binds to Instance["<Key>"]. PropertyChanged("Item[]") on a language change updates the target.
        var binding = new Binding($"[{Key}]")
        {
            Source = LocalizationManager.Instance,
            Mode = BindingMode.OneWay,
        };

        return binding.ProvideValue(serviceProvider);
    }
}
