using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using BusyGarden.Motion;
using BusyGarden.Motion.Data;
using BusyGarden.Wpf;
using Xunit;

namespace BusyGarden.Wpf.Tests;

[Collection("Animations")]
public sealed class MovesTests
{
    private static async Task With(bool animation, FrameworkElement content, Func<Task> check)
    {
        var (user, system) = (Animations.User, RayMotion.Current.System);
        var window = Ui.Hidden(new Window { Content = content });
        try
        {
            (Animations.User, RayMotion.Current.System) = (animation, true);
            await Ui.Settle();
            await check();
        }
        finally
        {
            window.Close();
            (Animations.User, RayMotion.Current.System) = (user, system);
        }
    }

    private static Task Wait(string timing) => Task.Delay(TimeSpan.FromSeconds(Timings.Get(timing).Seconds + .25));

    private static T Find<T>(DependencyObject root, Func<T, bool>? which = null) where T : DependencyObject
    {
        T? Look(DependencyObject at)
        {
            for (var i = 0; i < VisualTreeHelper.GetChildrenCount(at); i++)
            {
                var child = VisualTreeHelper.GetChild(at, i);
                if (child is T found && which?.Invoke(found) != false) return found;
                if (Look(child) is { } inner) return inner;
            }
            return null;
        }
        return Look(root) ?? throw new InvalidOperationException($"no {typeof(T).Name}");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task TickIsDrawnAndWipedOff(bool animation) => Ui.Run(async () =>
    {
        var box = new CheckBox { Content = "x", IsChecked = true };
        await With(animation, box, async () =>
        {
            var tick = Find<Path>(box);
            Assert.Equal((0, Visibility.Visible), (tick.StrokeDashOffset, tick.Visibility));
            box.IsChecked = false;
            Assert.Equal(animation, tick.Visibility == Visibility.Visible);
            await Wait("chevron");
            Assert.Equal(Visibility.Hidden, tick.Visibility);
            box.IsChecked = true;
            Assert.Equal(Visibility.Visible, tick.Visibility);
            await Wait("chevron");
            Assert.Equal(0, tick.StrokeDashOffset, 3);
        });
    });

    [Fact]
    public Task FrameComesFromTheOldChoice() => Ui.Run(async () =>
    {
        var panel = new StackPanel();
        foreach (var name in new[] { "a", "b", "c" })
        {
            var button = new RadioButton { Content = name, GroupName = "moves", IsChecked = name == "a" };
            button.SetResourceReference(FrameworkElement.StyleProperty, "PaletteChoice");
            panel.Children.Add(button);
        }
        await With(true, panel, async () =>
        {
            var last = (RadioButton)panel.Children[2];
            last.IsChecked = true;
            await Ui.Settle();
            var frame = Find<Border>(last, border => border.Name == "Frame");
            var move = ((TransformGroup)frame.RenderTransform).Children.OfType<TranslateTransform>().Single();
            Assert.InRange(move.Y, -200, -1);
            await Wait("bar");
            Assert.Equal(0, move.Y, 3);
        });
    });

    [Fact]
    public Task ColorsFlowAndComeToRest() => Ui.Run(async () =>
    {
        var theme = Theme.Current!;
        if (theme.Contrast) return;
        var pair = theme.Pair.Id;
        await With(true, new Border(), async () =>
        {
            Color Ink() => ((SolidColorBrush)Application.Current.FindResource("Ink")).Color;
            var old = Ink();
            theme.Choose(ThemeChoice.Dark);
            theme.ChoosePair("berry"); // In the middle of the way.
            Assert.Equal(old, Ink());
            await Wait("sign-colours");
            var brush = (SolidColorBrush)Application.Current.FindResource("Ink");
            Assert.True(brush.IsFrozen);
            Assert.Equal(Theme.Color(Motion.Data.Colors.Current.Themes.Dark.Ink), brush.Color);
        });
        theme.Choose(ThemeChoice.Light);
        theme.ChoosePair(pair);
    });

    [Fact]
    public Task DotGoesOutAndLightsUp() => Ui.Run(async () =>
    {
        var dot = new Ellipse { Width = 8, Height = 8 };
        Moves.SetDot(dot, false);
        await With(true, dot, async () =>
        {
            Assert.Equal(Visibility.Collapsed, dot.Visibility);
            Moves.SetDot(dot, true);
            Assert.Equal(Visibility.Visible, dot.Visibility);
            await Wait("kindle");
            Assert.Equal(1, dot.Opacity, 3);
            Moves.SetDot(dot, false);
            await Wait("lap-fade");
            Assert.Equal(Visibility.Collapsed, dot.Visibility);
        });
    });

    [Fact]
    public Task TrayIconFollowsTheLanternAndRests() => Ui.Run(async () =>
    {
        var flower = Flower.Get("physalis");
        await With(true, new Border(), async () =>
        {
            var state = new LanternState(true, RayMotion.Current);
            using var icon = new TrayIcon((_, _) => { }, "x");
            icon.Follow(flower, state);
            Assert.False(icon.Playing);
            state.Work(false, Animations.Now);
            Assert.True(icon.Playing);
            for (var i = 0; i < 100 && icon.Playing; i++) await Task.Delay(50);
            Assert.Equal((false, "погас"), (icon.Playing, state.State));
        });
    });

    [Fact]
    public Task HintGoesAway() => Ui.Run(async () =>
    {
        var hint = new TrayHint("x") { Sign = new FlowerSign() };
        await With(false, new Border(), async () =>
        {
            hint.Say("one", null, new System.Drawing.Rectangle(-20000, 0, 10, 10));
            Assert.True(hint.IsVisible);
            hint.Say("two", "more", new System.Drawing.Rectangle(-20000, 0, 10, 10));
            Assert.True(hint.IsVisible);
            hint.Leave();
            Assert.False(hint.IsVisible);
            hint.Close();
            await Ui.Settle();
        });
    });
}
