using System.Windows;
using System.Windows.Controls;
using BusyGarden.Wpf;

namespace BusyGarden.Gallery;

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
        var more = new MenuItem { Header = Speech.Text("menu.more") };
        more.Items.Add(new MenuItem { Header = Speech.Text("menu.inner") });
        foreach (var item in new object[]
                 {
                     new MenuItem { Header = Speech.Text("menu.open"), InputGestureText = "Enter" },
                     new MenuItem { Header = Speech.Text("menu.copy"), InputGestureText = "Ctrl+C" },
                     new Separator(),
                     new MenuItem { Header = Speech.Text("menu.on-top"), IsCheckable = true, IsChecked = true },
                     new MenuItem { Header = Speech.Text("menu.disabled"), IsEnabled = false }, more,
                 }) menu.Items.Add(item);
        Sign.SetIcon((MenuItem)menu.Items[0], "open-file");
        Sign.SetIcon((MenuItem)menu.Items[1], "copy");
        return menu;
    }
}
