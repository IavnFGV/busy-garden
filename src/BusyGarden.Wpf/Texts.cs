using System.ComponentModel;
using System.Windows;
using System.Windows.Data;
using System.Windows.Markup;

namespace BusyGarden.Wpf;

/// <summary>Tells open windows that the language has changed.</summary>
internal sealed class Texts : INotifyPropertyChanged
{
    internal static Texts Current { get; } = new();

    public event PropertyChangedEventHandler? PropertyChanged;
    public string this[string key] => Tongue.Text(key);

    internal static void Turn() => Current.PropertyChanged?.Invoke(Current, new(Binding.IndexerName));

    /// <summary>Draws the texts of a page again in another language. A page that is away does it when it comes back, and is not held in memory.</summary>
    internal static void Follow(FrameworkElement page, Action draw)
    {
        var drawn = Speech.Russian;
        void Draw()
        {
            if (drawn == Speech.Russian) return;
            drawn = Speech.Russian;
            draw();
        }
        page.Loaded += (_, _) => { Speech.Changed -= Draw; Speech.Changed += Draw; Draw(); };
        page.Unloaded += (_, _) => Speech.Changed -= Draw;
    }
}

/// <summary>A text by its key: Content="{w:Text update.check}". It changes together with the language, also in an open window.</summary>
[MarkupExtensionReturnType(typeof(object))]
public sealed class TextExtension(string key) : MarkupExtension
{
    [ConstructorArgument("key")] public string Key { get; } = key;

    public override object ProvideValue(IServiceProvider serviceProvider) =>
        serviceProvider.GetService(typeof(IProvideValueTarget)) is IProvideValueTarget { TargetProperty: DependencyProperty }
            ? new Binding($"[{Key}]") { Source = Texts.Current, Mode = BindingMode.OneWay }.ProvideValue(serviceProvider)
            : Tongue.Text(Key);
}
