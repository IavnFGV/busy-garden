using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using Palisadnik.Motion.Data;

namespace Palisadnik.Wpf;

/// <summary>
/// The icon of a button, of a menu item or of a section in a list by its name: w:Sign.Icon="settings". Everything else comes by itself:
/// the drawing, the flower of the program under the mouse, the way back, the tooltip when there are no words.
/// The rules are in style/icons.md.
/// </summary>
public static class Sign
{
    public const double Size = 24;

    public static readonly DependencyProperty IconProperty = DependencyProperty.RegisterAttached("Icon", typeof(string), typeof(Sign),
        new PropertyMetadata(null, Changed));

    public static string? GetIcon(DependencyObject owner) => (string?)owner.GetValue(IconProperty);
    public static void SetIcon(DependencyObject owner, string? name) => owner.SetValue(IconProperty, name);

    private static void Changed(DependencyObject owner, DependencyPropertyChangedEventArgs e)
    {
        var icon = e.NewValue is string name ? Icons.Get(name) : null; // A wrong name fails here, when the window is made.
        switch (owner)
        {
            case MenuItem item:
                item.Icon = icon == null ? null : new MenuIconView { Icon = icon.Id, Width = Size, Height = Size };
                break;
            case ButtonBase or ListBoxItem:
                var button = (ContentControl)owner;
                button.ContentTemplate = icon == null ? null : Template(icon.Id);
                button.Loaded -= Name;
                if (icon == null) break;
                button.Loaded += Name;
                if (button.IsLoaded) Name(button, new RoutedEventArgs());
                break;
            default:
                throw new InvalidOperationException($"Sign.Icon is for buttons, menu items and sections, not for {owner.GetType().Name}.");
        }
    }

    private static void Name(object sender, RoutedEventArgs e)
    {
        var button = (ContentControl)sender;
        if (button.Content != null || GetIcon(button) is not { } id) return;
        var name = Icons.Get(id).Title;
        button.ToolTip ??= name;
        if (AutomationProperties.GetName(button) == "") AutomationProperties.SetName(button, name);
    }

    // The icon and then whatever the button holds.
    private static DataTemplate Template(string id)
    {
        var row = new FrameworkElementFactory(typeof(DockPanel));
        var icon = new FrameworkElementFactory(typeof(MenuIconView));
        icon.SetValue(MenuIconView.IconProperty, id);
        icon.SetValue(FrameworkElement.WidthProperty, Size);
        icon.SetValue(FrameworkElement.HeightProperty, Size);
        row.AppendChild(icon);
        var words = new FrameworkElementFactory(typeof(ContentPresenter));
        words.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        words.SetBinding(ContentPresenter.ContentProperty, new Binding());
        words.SetBinding(FrameworkElement.MarginProperty, new Binding { Converter = new Gap() });
        row.AppendChild(words);
        return new DataTemplate { VisualTree = row };
    }

    private sealed class Gap : IValueConverter
    {
        public object Convert(object? value, Type target, object parameter, System.Globalization.CultureInfo culture) => new Thickness(value == null ? 0 : 8, 0, 0, 0);
        public object ConvertBack(object value, Type target, object parameter, System.Globalization.CultureInfo culture) => throw new NotSupportedException();
    }
}
