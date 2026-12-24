using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using BusyGarden.Motion;
using BusyGarden.Motion.Data;
using BusyGarden.Wpf;
using Xunit;

namespace BusyGarden.Wpf.Tests;

[Collection("Animations")] // They switch the animation of the whole program.
public sealed class EyeViewTests
{
    private static readonly Flower Flower = Flower.Get("eyebright");
    private static readonly Eye Eye = Eye.Of(Flower)!;
    private static readonly Color Gold = Color.FromRgb(255, 200, 0), Rose = Color.FromRgb(200, 0, 100), Violet = Color.FromRgb(120, 0, 200), Dark = Color.FromRgb(10, 20, 30);
    private static readonly LiveSign.Look Look = new(Rose, Violet, Gold, Dark);

    private static Color[] Draw(int size, Action<DrawingContext> draw)
    {
        var picture = new DrawingVisual();
        using (var canvas = picture.RenderOpen())
        {
            canvas.DrawRectangle(Brushes.White, null, new Rect(0, 0, size, size));
            draw(canvas);
        }
        var bitmap = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(picture);
        var bytes = new byte[size * size * 4];
        bitmap.CopyPixels(bytes, size * 4, 0);
        return [.. Enumerable.Range(0, size * size).Select(i => Color.FromRgb(bytes[i * 4 + 2], bytes[i * 4 + 1], bytes[i * 4]))];
    }

    private static Color[] Draw(EyePose pose, int size, EyePainter.Colors? colors = null) => Draw(size, canvas => EyePainter.Draw(canvas, new Rect(0, 0, size, size), Eye.Draw(pose, size),
        colors ?? new(Rose, Violet, Gold, Dark, Theme.Color(Flower.Eye!.Ink))));

    private static int Yellow(Color[] points) => points.Count(p => p.R > 180 && p.G > 140 && p.B < 100);
    private static double Far(Color[] a, Color[] b) => a.Zip(b).Average(p => (Math.Abs(p.First.R - p.Second.R) + Math.Abs(p.First.G - p.Second.G) + Math.Abs(p.First.B - p.Second.B)) / 3.0);

    private static async Task With(bool animation, UIElement content, Func<Task> check)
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

    private static void Mouse(UIElement at, bool enters) =>
        at.RaiseEvent(new MouseEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0) { RoutedEvent = enters ? UIElement.MouseEnterEvent : UIElement.MouseLeaveEvent });

    [Theory]
    [InlineData(16)]
    [InlineData(20)]
    [InlineData(24)]
    [InlineData(32)]
    [InlineData(120)]
    public void EyeIsSeenOnlyUnderTheLid(int size) => Ui.Run(() =>
    {
        var (open, dozes, shut) = (Yellow(Draw(EyePose.Calm, size)), Yellow(Draw(Eye.Drowsy, size)), Yellow(Draw(new EyePose(0), size)));
        Assert.True(open > dozes && dozes > 0, $"{open} {dozes}");
        Assert.Equal(0, shut);
    });

    [Fact]
    public void PupilIsOverTheYellowAndIsAHoleInOneColor() => Ui.Run(() =>
    {
        var spot = Eye.Draw(EyePose.Calm, 120);
        var row = (int)(60 + spot.Pupil.Y * 60 / spot.Reach);
        Assert.Equal(Theme.Color(Flower.Eye!.Ink), Draw(EyePose.Calm, 120)[row * 120 + 60]);
        var plain = Draw(EyePose.Calm, 120, new(Dark, Dark, Dark, Dark, Theme.Color(Flower.Eye.Ink)));
        Assert.Equal(System.Windows.Media.Colors.White, plain[row * 120 + 60]);
        Assert.All(plain, p => Assert.InRange(Math.Abs((255 - p.R) / 245.0 - (255 - p.B) / 225.0), 0, .02)); // Only this color and its edges.
    });

    [Fact]
    public void FlightEndsAsTheSignInTheHeader() => Ui.Run(() =>
    {
        var icon = Icons.Get("settings");
        foreach (var size in new[] { 34, 72 })
        {
            var box = new Rect(0, 0, size, size);
            var live = LiveSign.Of(Flower)!;
            var sign = Draw(size, canvas => live.Sign(canvas, box, Look));
            Color[] At(double t, RayIcon? from, RayIcon? to) => Draw(size, canvas => live.Fly(canvas, box, from, to, t, size, Look, Dark));
            Assert.Equal(sign, At(1, icon, null));
            Assert.Equal(sign, At(0, null, icon));
            Assert.Equal(sign, At(.3, null, null));
            // Nothing jumps in the middle, where the icon has opened.
            foreach (var (from, to) in new[] { (icon, null), (null, icon), (icon, Icons.Get("view")) }) Assert.InRange(Far(At(.4999, from, to), At(.5, from, to)), 0, 7);
        }
    });

    [Fact]
    public Task SignShowsTheBoardAndRests() => Ui.Run(async () =>
    {
        var state = new EyeState(Flower, RayMotion.Current);
        var sign = new FlowerSign { Flower = Flower, Width = 72, Height = 72, BloomOnHover = true, Stage = state };
        await With(true, sign, async () =>
        {
            Assert.False(sign.IsAnimating);
            state.Waits("a", Animations.Now);
            Assert.True(sign.IsAnimating);
            for (var i = 0; i < 100 && sign.IsAnimating; i++) await Task.Delay(50);
            Assert.Equal((false, "смотрит"), (sign.IsAnimating, state.State));
            Mouse(sign, true);
            Assert.True(sign.IsAnimating);
            Mouse(sign, false);
            for (var i = 0; i < 100 && sign.IsAnimating; i++) await Task.Delay(50);
            Assert.False(sign.IsAnimating);
            sign.Stage = new LanternState(true, RayMotion.Current); // Not its own: it is not heard.
            ((LanternState)sign.Stage).Work(false, Animations.Now);
            Assert.False(sign.IsAnimating);
        });
        Assert.False(sign.IsAnimating);
    });

    [Fact]
    public Task WithoutAnimationTheResultIsThereAtOnce() => Ui.Run(async () =>
    {
        var state = new EyeState(Flower, RayMotion.Current);
        var sign = new FlowerSign { Flower = Flower, Width = 72, Height = 72, BloomOnHover = true, Stage = state };
        var icon = new MenuIconView { Flower = Flower, Icon = "settings", Width = 24, Height = 24 };
        using var clock = new TrayIcon((_, _) => { }, "x");
        await With(false, new StackPanel { Children = { sign, icon } }, () =>
        {
            clock.Follow(Flower, state);
            state.Waits("a", Animations.Now);
            Mouse(sign, true);
            Mouse(icon, true);
            Assert.Equal((false, false, false), (sign.IsAnimating, icon.IsAnimating, clock.Playing));
            Assert.Equal(EyePose.Calm, state.At(Animations.Now));
            return Task.CompletedTask;
        });
    });

    [Fact]
    public Task ClockAsksForFramesOnlyOnTheWay() => Ui.Run(async () =>
    {
        await With(true, new Border(), async () =>
        {
            var state = new EyeState(Flower, RayMotion.Current);
            using var clock = new TrayIcon((_, _) => { }, "x");
            clock.Follow(Flower, state);
            Assert.False(clock.Playing);
            state.Waits("a", Animations.Now);
            Assert.True(clock.Playing);
            for (var i = 0; i < 100 && clock.Playing; i++) await Task.Delay(50);
            Assert.Equal((false, "смотрит"), (clock.Playing, state.State));
            state.Answered("a", Animations.Now);
            Assert.True(clock.Playing);
            for (var i = 0; i < 100 && clock.Playing; i++) await Task.Delay(50);
            Assert.Equal((false, "дремлет"), (clock.Playing, state.State));
        });
    });

    [Fact]
    public void EveryIconOpensIntoTheEye() => Ui.Run(() =>
    {
        var live = LiveSign.Of(Flower)!;
        foreach (var icon in Icons.All)
        {
            Assert.NotNull(live.IconOf(icon, RayMotion.Current));
            Assert.True(live.Flies(icon, null) && live.Flies(null, icon));
            var picture = Draw(48, canvas => Assert.True(live.Unfold(canvas, new Rect(0, 0, 48, 48), icon, 1, Look)));
            Assert.True(Yellow(picture) > 20, icon.Id);
        }
    });

    [Fact]
    public void RaysDoNotHaveALiveSign() => Ui.Run(() =>
    {
        Assert.Null(LiveSign.Of(Flower.Get("daisy")));
        Assert.Null(LiveSign.Of(Flower.Get("iris")));
        Assert.NotNull(LiveSign.Of(Flower.Get("physalis")));
    });
}
