using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Palisadnik.Motion;
using Palisadnik.Motion.Data;
using Palisadnik.Wpf;
using Xunit;

namespace Palisadnik.Wpf.Tests;

public sealed class RayViewTests
{
    [Fact]
    public Task FlowerMovesOnlyWhileNeeded() => Ui.Run(async () =>
    {
        var user = Animations.User;
        var system = RayMotion.Current.System;
        var sign = new FlowerSign { Flower = Flower.Get("iris"), BloomOnHover = true, Width = 72, Height = 72 };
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

    [Fact]
    public Task MenuFollowsItsOwner() => Ui.Run(async () =>
    {
        var user = Animations.User;
        var system = RayMotion.Current.System;
        var icon = new MenuIconView { Flower = Flower.Get("iris"), MenuIcon = MenuIcon.Settings, Width = 24, Height = 24 };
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

}
