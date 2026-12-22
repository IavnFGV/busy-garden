using System.Windows;
using System.Windows.Controls;
using Palisadnik.Wpf;

namespace Palisadnik.Gallery;

public partial class ElementsPage : UserControl
{
    public ElementsPage()
    {
        InitializeComponent();
        BareSign.Content = new FlowerSign();
    }

    private void OpenMenu(object sender, RoutedEventArgs e) => Fill(ContextMenus.ForButton(MenuButton)).IsOpen = true;

    internal static ContextMenu Fill(ContextMenu menu)
    {
        var more = new MenuItem { Header = Speech.Of("Ещё", "More") };
        more.Items.Add(new MenuItem { Header = Speech.Of("Вложенный пункт", "Inner item") });
        foreach (var item in new object[]
                 {
                     new MenuItem { Header = Speech.Of("Открыть", "Open"), InputGestureText = "Enter" },
                     new MenuItem { Header = Speech.Of("Копировать", "Copy"), InputGestureText = "Ctrl+C" },
                     new Separator(),
                     new MenuItem { Header = Speech.Of("Поверх окон", "On top"), IsCheckable = true, IsChecked = true },
                     new MenuItem { Header = Speech.Of("Недоступно", "Disabled"), IsEnabled = false }, more,
                 }) menu.Items.Add(item);
        Sign.SetIcon((MenuItem)menu.Items[0], "open-file");
        Sign.SetIcon((MenuItem)menu.Items[1], "copy");
        return menu;
    }
}
