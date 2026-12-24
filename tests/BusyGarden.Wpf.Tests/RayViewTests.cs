using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using BusyGarden.Motion;
using BusyGarden.Motion.Data;
using BusyGarden.Wpf;
using Xunit;

namespace BusyGarden.Wpf.Tests;

[Collection("Animations")] // They switch the animation of the whole program.
public sealed class RayViewTests
{
    [Fact]
    public Task FlowerMovesOnlyWhileNeeded() => Ui.Run(async () =>
    {
        var user = Animations.User;
        var system = RayMotion.Current.System;
        var sign = new FlowerSign { Flower = Flower.Get("daisy"), BloomOnHover = true, Width = 72, Height = 72 };
        var window = Ui.Hidden(new Window { Content = sign });
        try
        {
            Animations.User = true;
            RayMotion.Current.System = true;
            await Ui.Settle();
            Assert.False(sign.IsAnimating);
            Assert.Equal(0, sign.Frames);
            sign.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = UIElement.MouseEnterEvent });
            Assert.True(sign.IsAnimating);
            sign.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = UIElement.MouseLeaveEvent });
            await Task.Delay(TimeSpan.FromSeconds(Timings.Get("hover").Seconds) + TimeSpan.FromMilliseconds(100));
            await Ui.Settle();
            Assert.False(sign.IsAnimating);
            sign.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = UIElement.MouseEnterEvent });
            Assert.True(sign.IsAnimating);
            Animations.User = false;
            Assert.False(RayMotion.Current.User);
            Assert.False(sign.IsAnimating);
            Animations.User = true;
            Assert.True(sign.IsAnimating);
            window.Content = null;
            await Ui.Settle();
            Assert.False(sign.IsAnimating);
            var frames = sign.Frames;
            RayMotion.Current.User = false;
            RayMotion.Current.User = true;
            await Ui.Settle();
            Assert.False(sign.IsAnimating);
            Assert.Equal(frames, sign.Frames);
        }
        finally
        {
            window.Close();
            Animations.User = user;
            RayMotion.Current.System = system;
        }
    });

    [Theory]
    [InlineData("iris", "Ирис")]
    [InlineData("iris", "Iris")]
    [InlineData("daisy", "Daisy")]
    public Task NameHidesInTheFlowerAndComesBack(string flower, string text) => Ui.Run(async () =>
    {
        var (user, system) = (Animations.User, RayMotion.Current.System);
        var name = new NameView { Flower = Flower.Get(flower), Text = text, Width = 170, Height = 54, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        var window = Ui.Hidden(new Window { Content = name });
        try
        {
            Animations.User = RayMotion.Current.System = true;
            await Ui.Settle();
            var word = Picture(name);
            name.Fold();
            Assert.True(name.Folded && name.IsAnimating);
            await Rest(name);
            var folded = Picture(name);
            Assert.NotEqual(word, folded);

            // Another page and back: the picture stays.
            window.Content = null;
            await Ui.Settle();
            window.Content = name;
            await Ui.Settle();
            Assert.Equal(folded, Picture(name));

            name.Animate();
            Assert.True(!name.Folded && name.IsAnimating);
            await Rest(name);
            Assert.Equal(word, Picture(name));

            Animations.User = false;
            name.Fold();
            Assert.False(name.IsAnimating);
            Assert.Equal(folded, Picture(name));
        }
        finally
        {
            window.Close();
            (Animations.User, RayMotion.Current.System) = (user, system);
        }
    });

    private static async Task Rest(RayView view)
    {
        for (var i = 0; i < 250 && view.IsAnimating; i++) await Task.Delay(20);
        Assert.False(view.IsAnimating);
        await Ui.Settle();
    }

    private static byte[] Picture(FrameworkElement view)
    {
        view.UpdateLayout();
        var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap(170, 54, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(view);
        var pixels = new byte[170 * 54 * 4];
        bitmap.CopyPixels(pixels, 170 * 4, 0);
        return pixels;
    }

    // The tail of the daisy at rest: of the color of the program, and never lost where everything has one color.
    [Theory]
    [InlineData(null, false)]
    [InlineData("berry", false)]
    [InlineData("berry", true)]
    [InlineData(null, true)]
    public void IconHasTheColorsOfItsPlace(string? pair, bool dark) => Ui.Run(() =>
    {
        if (Icons.All.All(icon => icon.Id != "test-red"))
            Icons.Register("""[{ "id": "test-red", "class": "action", "name": "Красный", "color": "Record", "lines": [{ "points": [[-0.5, -0.4], [0.5, -0.4]] }, { "points": [[-0.5, 0.4], [0.5, 0.4]], "hero": true }] }]""");
        var usual = pair == null ? Theme.ContrastColors() : Theme.Colors(BusyGarden.Motion.Data.Colors.Current.Pair(pair), dark, Flower.Get("daisy"));
        Color Of(string name) => ((SolidColorBrush)usual[name]).Color;

        foreach (var (icon, filled, ink, hero) in new[]
        {
            ("settings", false, "Ink", pair == null ? "Ink" : "Accent"), ("test-red", false, "Record", "Record"),
            ("settings", true, "OnAccent", "OnAccent"), ("test-red", true, "OnAccent", "OnAccent"),
        })
        {
            var button = new System.Windows.Controls.Button { Content = new MenuIconView { Icon = icon, Width = 96, Height = 96, Flower = Flower.Get("daisy") } };
            if (filled) button.SetResourceReference(FrameworkElement.StyleProperty, "Primary");
            var window = new Window { Content = button };
            window.Resources.MergedDictionaries.Add(usual);
            Ui.Hidden(window);
            try
            {
                var seen = Seen((FrameworkElement)button.Content);
                var wanted = new[] { Of(ink), Of(hero) }.ToHashSet();
                Assert.All(wanted, color => Assert.Contains(color, seen));
                foreach (var other in new[] { "Ink", "Accent", "Record", "OnAccent" }.Select(Of).Where(color => !wanted.Contains(color))) Assert.DoesNotContain(other, seen);
            }
            finally { window.Close(); }
        }

        static HashSet<Color> Seen(FrameworkElement view)
        {
            var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap(200, 200, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(view);
            var pixels = new byte[200 * 200 * 4];
            bitmap.CopyPixels(pixels, 200 * 4, 0);
            return pixels.Chunk(4).Where(p => p[3] == 255).Select(p => Color.FromRgb(p[2], p[1], p[0])).ToHashSet();
        }
    });

    [Fact]
    public Task MenuFollowsItsOwner() => Ui.Run(async () =>
    {
        var user = Animations.User;
        var system = RayMotion.Current.System;
        var icon = new MenuIconView { Icon = "settings", Width = 24, Height = 24 };
        var button = new System.Windows.Controls.Button { Content = icon };
        var window = Ui.Hidden(new Window { Content = button });
        try
        {
            Animations.User = true;
            RayMotion.Current.System = true;
            await Ui.Settle();
            Assert.False(icon.IsAnimating);
            button.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = UIElement.MouseEnterEvent });
            Assert.True(icon.IsAnimating);
            button.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = UIElement.MouseLeaveEvent });
            await Task.Delay(TimeSpan.FromSeconds(Timings.Get("hover").Seconds) + TimeSpan.FromMilliseconds(100));
            await Ui.Settle();
            Assert.False(icon.IsAnimating);
            button.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = UIElement.MouseEnterEvent });
            Assert.True(icon.IsAnimating);
            RayMotion.Current.System = false;
            Assert.False(icon.IsAnimating);
            Assert.False(Animations.Allowed);
        }
        finally
        {
            window.Close();
            Animations.User = user;
            RayMotion.Current.System = system;
        }
    });

    [Fact]
    public void SignColorsFollowTheme() => Ui.Run(() =>
    {
        var theme = Theme.Current!;
        var choice = theme.Choice;
        var sign = new FlowerSign { Flower = Flower.Get("iris"), Width = 72, Height = 72 };
        var window = Ui.Hidden(new Window { Content = sign });
        try
        {
            theme.Choose(ThemeChoice.Light);
            var light = sign.Palette;
            theme.Choose(ThemeChoice.Dark);
            var dark = sign.Palette;
            Assert.NotEqual(light, dark);
        }
        finally { window.Close(); theme.Choose(choice); }
    });

    [Fact]
    public Task ButtonNeedsOnlyTheNameOfItsIcon() => Ui.Run(async () =>
    {
        var words = new System.Windows.Controls.Button { Content = "Настройки" };
        var bare = new System.Windows.Controls.Button();
        Sign.SetIcon(words, "settings");
        Sign.SetIcon(bare, "delete");
        var window = Ui.Hidden(new Window { Content = new System.Windows.Controls.StackPanel { Children = { words, bare } } });
        var (user, system) = (Animations.User, RayMotion.Current.System);
        try
        {
            (Animations.User, RayMotion.Current.System) = (true, true);
            await Ui.Settle();
            var icon = Find(words)!;
            Assert.Equal(Theme.Current!.Flower, icon.Flower);
            Assert.Null(words.ToolTip);
            Assert.Equal("Удалить", bare.ToolTip);
            Assert.Equal("Удалить", System.Windows.Automation.AutomationProperties.GetName(bare));
            words.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = UIElement.MouseEnterEvent });
            Assert.True(icon.IsAnimating);
            Assert.False(Find(bare)!.IsAnimating);
            Assert.Throws<KeyNotFoundException>(() => Sign.SetIcon(words, "нет-такого"));
        }
        finally
        {
            window.Close();
            (Animations.User, RayMotion.Current.System) = (user, system);
        }
    });

    // The mouse is on the whole row of a section and not only on its icon; a choice or a click brings the icon back.
    [Fact]
    public Task SectionPlaysUntilItIsChosen() => Ui.Run(async () =>
    {
        var item = new System.Windows.Controls.ListBoxItem { Content = "Вид" };
        Sign.SetIcon(item, "view");
        var window = Ui.Hidden(new Window { Content = new System.Windows.Controls.ListBox { Items = { item } } });
        var (user, system) = (Animations.User, RayMotion.Current.System);
        try
        {
            (Animations.User, RayMotion.Current.System) = (true, true);
            await Ui.Settle();
            var icon = Find(item)!;
            item.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = UIElement.MouseEnterEvent });
            Assert.True(icon.IsAnimating);
            item.IsSelected = true;
            await Rest(icon);
        }
        finally
        {
            window.Close();
            (Animations.User, RayMotion.Current.System) = (user, system);
        }
    });

    private static MenuIconView? Find(DependencyObject at) => at as MenuIconView
        ?? Enumerable.Range(0, VisualTreeHelper.GetChildrenCount(at)).Select(i => Find(VisualTreeHelper.GetChild(at, i))).FirstOrDefault(x => x != null);

    [Fact]
    public Task FlowerWithoutItsOwnLifeStandsStill() => Ui.Run(async () =>
    {
        // A flower of its own: the iris gets its life when its program joins.
        var calm = Flower.Get("iris") with { Id = "test-calm" };
        var sign = new FlowerSign { Flower = calm, BloomOnHover = true, Width = 72, Height = 72 };
        var window = Ui.Hidden(new Window { Content = sign });
        var (user, system) = (Animations.User, RayMotion.Current.System);
        try
        {
            (Animations.User, RayMotion.Current.System) = (true, true);
            await Ui.Settle();
            sign.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = UIElement.MouseEnterEvent });
            Assert.False(sign.IsAnimating);
        }
        finally
        {
            window.Close();
            (Animations.User, RayMotion.Current.System) = (user, system);
        }
    });
}
