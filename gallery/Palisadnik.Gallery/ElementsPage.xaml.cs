using System.Windows;
using System.Windows.Controls;
using Palisadnik.Wpf;

namespace Palisadnik.Gallery;

public partial class ElementsPage : UserControl
{
    public ElementsPage()
    {
        InitializeComponent();
        BareSign.Content = new FlowerSign { Flower = Palisadnik.Motion.Data.Flower.Get("iris") };
    }

    private void OpenMenu(object sender, RoutedEventArgs e) => Fill(ContextMenus.ForButton(MenuButton)).IsOpen = true;

    internal static ContextMenu Fill(ContextMenu menu)
    {
        var more = new MenuItem { Header = "Ещё" };
        more.Items.Add(new MenuItem { Header = "Вложенный пункт" });
        foreach (var item in new object[]
                 {
                     new MenuItem { Header = "Открыть", InputGestureText = "Enter", Icon = App.MenuSign(Palisadnik.Motion.MenuIcon.OpenFile) },
                     new MenuItem { Header = "Копировать", InputGestureText = "Ctrl+C", Icon = App.Glyph("M2,2 H11 V11 H2 Z M7,15 H16 V6") },
                     new Separator(),
                     new MenuItem { Header = "Поверх окон", IsCheckable = true, IsChecked = true },
                     new MenuItem { Header = "Недоступно", IsEnabled = false }, more,
                 }) menu.Items.Add(item);
        return menu;
    }
}
