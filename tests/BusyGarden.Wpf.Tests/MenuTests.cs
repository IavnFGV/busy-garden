using System.Drawing;
using System.Windows.Automation;
using System.Windows.Controls;
using Xunit;

namespace BusyGarden.Wpf.Tests;

public class MenuTests
{
    private static readonly Rectangle Work = new(0, 0, 1920, 1032);
    private static readonly Size Menu = new(300, 260);

    [Theory]
    [InlineData(1700, 1036, 0, 0, 1920, 1032, 1424, 760, 0, 16)] // Taskbar below.
    [InlineData(1700, 10, 0, 48, 1920, 1032, 1424, 60, 0, -16)] // Above.
    [InlineData(1880, 900, 0, 0, 1860, 1080, 1548, 664, 16, 0)] // At the right.
    [InlineData(10, 900, 60, 0, 1860, 1080, 72, 664, -16, 0)] // At the left.
    [InlineData(1700, 900, 0, 0, 1920, 1032, 1424, 628, 0, 16)] // In the flyout of hidden icons.
    public void TrayMenuComesFromTheTaskbar(int x, int y, int workX, int workY, int workWidth, int workHeight, int menuX, int menuY, double slideX, double slideY)
    {
        var (icon, work) = (new Rectangle(x, y, 24, 24), new Rectangle(workX, workY, workWidth, workHeight));
        Assert.Equal(new Rectangle(new Point(menuX, menuY), Menu), TrayPlacement.Beside(icon, work, Menu, 12));
        Assert.Equal(new System.Windows.Vector(slideX, slideY), TrayPlacement.Slide(icon, work));
    }

    [Fact]
    public void TrayMenuStaysInTheWorkArea()
    {
        Assert.True(Work.Contains(TrayPlacement.Beside(new(5, 1036, 24, 24), Work, Menu, 12)));
        Assert.True(Work.Contains(TrayPlacement.Beside(new(1700, 1036, 24, 24), Work, new(3000, 3000), 12)));
    }

    [Theory]
    [InlineData(100, 100)] // On from the pointer.
    [InlineData(900, 700)] // No room: to the other side.
    [InlineData(800, 800)] // Just fits.
    public void ContextMenuTurnsOnlyAtTheEdge(double pointer, double place) =>
        Assert.Equal(place, MenuPlacement.Axis(pointer, pointer, 200, 0, 1000));

    [Fact]
    public void ContextMenuLargerThanTheScreenStartsAtItsEdge() => Assert.Equal(0, MenuPlacement.Axis(500, 500, 2000, 0, 1000));

    [Fact]
    public void RefusedIconIsTriedAgainMoreRarely()
    {
        var (answer, sent) = (false, 0);
        var shell = new TrayShell(_ => { sent++; return answer; });
        var now = DateTime.UnixEpoch;
        Assert.Equal(TrayShell.Shortest, shell.Update("a", now));
        var after = sent;
        Assert.NotNull(shell.Update("a", now));
        Assert.Equal(after, sent); // Too early.
        Assert.Equal(TrayShell.Shortest * 2, shell.Update("a", now + TrayShell.Shortest));
        answer = true;
        Assert.Null(shell.Update("b", now + TrayShell.Shortest)); // A new state does not wait.
        after = sent;
        Assert.Null(shell.Update("b", now));
        Assert.Equal(after, sent);
    }

    // The author has noticed that the flower stood aside from the icons.
    [Fact]
    public void TrayMenuKeepsTheSignOverTheIcons() => Ui.Run(() =>
    {
        var menu = new TrayMenu("Образец") { Unwatched = true, Sign = new FlowerSign() };
        menu.Items = [new("Начать", () => { }) { Icon = "start" }, new("Настройки", () => { }) { Icon = "settings", Dot = "новая версия" }];
        Ui.Hidden(menu);
        double Left(System.Windows.FrameworkElement at) => at.TransformToAncestor(menu.Card).Transform(new()).X;
        var sign = Left(menu.SignPlace) + menu.SignPlace.ActualWidth / 2;
        foreach (var row in menu.List.Children.OfType<Button>().Select(button => (DockPanel)button.Content))
        {
            var (icon, words) = (row.Children.OfType<MenuIconView>().Single(), row.Children.OfType<TextBlock>().Single());
            Assert.Equal(Left(icon) + icon.ActualWidth / 2, sign, .5);
            Assert.Equal(Left(words), Left(menu.NameText), .5);
        }
        menu.CloseForGood();
    });

    [Fact]
    public void TrayMenuShowsWhatTheProgramGives() => Ui.Run(() =>
    {
        var chosen = 0;
        const string icon = "start";
        var menu = new TrayMenu("Образец") { Unwatched = true };
        var near = "";
        menu.Near += item => near = item.Text;
        TrayMenuItem[] Items() => [new("Начать", () => chosen++) { Icon = icon }, new("Настройки", () => { }) { Dot = "есть новая версия", Enabled = false }, new("Выйти", () => { }) { Separated = true }];
        menu.Items = Items();
        menu.Items = Items();
        Ui.Hidden(menu);
        Assert.Equal(System.Windows.Visibility.Collapsed, menu.StateBox.Visibility);
        menu.SetState("Идёт работа");
        Assert.Equal(System.Windows.Visibility.Visible, menu.StateBox.Visibility);

        var buttons = menu.List.Children.OfType<Button>().ToArray();
        Assert.Equal(["Начать", "Настройки, есть новая версия", "Выйти"], buttons.Select(AutomationProperties.GetName));
        Assert.False(buttons[1].IsEnabled);
        buttons[0].RaiseEvent(new System.Windows.Input.MouseEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0) { RoutedEvent = System.Windows.Input.Mouse.MouseEnterEvent });
        Assert.Equal("Начать", near);
        buttons[0].RaiseEvent(new(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        Assert.Equal(1, chosen);
        Assert.True(menu.Place.Item.Contains(menu.Place.Icon) && menu.Place.Icon.Width > 0);
        Assert.False(menu.IsVisible);
        menu.CloseForGood();
    });
}
