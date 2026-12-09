using System.Windows.Data;
using System.Windows.Markup;
using LumenPlayer.Core.Localization;

namespace LumenPlayer.App.Localization;

/// <summary>
/// XAML-owy odpowiednik <see cref="LocalizationService.T"/>: wiąże tekst z wpisem
/// tłumaczenia, dzięki czemu zmiana języka odświeża interfejs bez restartu.
/// </summary>
[MarkupExtensionReturnType(typeof(string))]
public sealed class TranslateExtension : MarkupExtension
{
    public TranslateExtension()
    {
    }

    public TranslateExtension(string text) => Text = text;

    [ConstructorArgument("text")]
    public string Text { get; set; } = string.Empty;

    public override object ProvideValue(IServiceProvider serviceProvider)
    {
        var entry = LocalizationService.Instance.GetEntry(Text);
        var binding = new Binding(nameof(TranslationEntry.Value))
        {
            Source = entry,
            Mode = BindingMode.OneWay
        };

        return binding.ProvideValue(serviceProvider);
    }
}
