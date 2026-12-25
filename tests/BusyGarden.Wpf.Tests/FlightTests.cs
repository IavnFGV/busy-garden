using BusyGarden.Motion.Data;
using BusyGarden.Motion;
using BusyGarden.Gallery.Iris;
using System.Windows;
using System.Windows.Threading;
using System.Windows.Interop;
using System.Runtime.InteropServices;
using BusyGarden.Wpf;
using Xunit;

namespace BusyGarden.Wpf.Tests;

[CollectionDefinition("Flights", DisableParallelization = true)]
public class FlightCollection { }

[Collection("Flights")]
public class FlightTests
{
    [DllImport("user32.dll")] private static extern IntPtr GetWindowLongPtr(IntPtr window, int index);

    [Fact]
    public void OverlayNeverTakesInput() => Ui.Run(() =>
    {
        var layer = new SceneLayer();
        try
        {
            layer.Present(new Rect(-20000, 0, 100, 100));
            var style = GetWindowLongPtr(new WindowInteropHelper(layer).Handle, -20).ToInt64();
            Assert.Equal(0x08000020L, style & 0x08000020L);
            Assert.False(layer.ShowInTaskbar);
            Assert.False(layer.ShowActivated);
            Assert.False(layer.IsHitTestVisible);
        }
        finally { layer.Close(); }
    });

    [Fact]
    public void HintStaysInsideWorkArea() => Ui.Run(() =>
    {
        var work = new Rect(-1200, 40, 1200, 800);
        foreach (var word in new[] { new Rect(-1300, 0, 10, 10), new Rect(-10, 830, 40, 20), new Rect(300, 900, 20, 10) })
            Assert.True(work.Contains(TextHint.Place(word, new Size(200, 40), work)));
        Assert.Equal(work, TextHint.Place(new Rect(-5, 800, 20, 20), new Size(2000, 1000), work));
    });

    [Fact]
    public async Task DisabledFlightShowsImmediatelyAndCloses() => await Ui.Run(async () =>
    {
        var previous = Animations.User;
        Animations.User = false;
        var window = new BusyGardenWindow { Left = -20000, Top = 0, Width = 400, Height = 240, ShowActivated = false, ShowInTaskbar = false };
        try
        {
            window.OpenFrom(new Rect(-20000, 0, 24, 24));
            Assert.True(window.IsVisible);
            Assert.False(window.AppearOnShow);
            Assert.Equal(1, window.Opacity);
            window.OpenFrom(new Rect(-20000, 0, 24, 24));
            WindowFlight.Close(window);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.False(window.IsVisible);
        }
        finally { if (window.IsVisible) window.CloseForGood(); Animations.User = previous; }
    });

    [Fact]
    public async Task CloseDuringPreparationDoesNotRevealWindow() => await Ui.Run(async () =>
    {
        var previous = (Animations.User, BusyGarden.Motion.RayMotion.Current.System);
        (Animations.User, BusyGarden.Motion.RayMotion.Current.System) = (true, true);
        var window = new BusyGardenWindow { Left = -20000, Top = 0, Width = 400, Height = 240, ShowActivated = false, ShowInTaskbar = false };
        var repeat = new BusyGardenWindow { Left = -20000, Top = 0, Width = 400, Height = 240, ShowActivated = false, ShowInTaskbar = false };
        try
        {
            window.OpenFrom(new Rect(-20000, 0, 24, 24));
            window.OpenFrom(new Rect(-20000, 0, 24, 24));
            repeat.OpenFrom(new Rect(-20000, 0, 24, 24));
            Assert.False(repeat.IsVisible);
            WindowFlight.Close(window);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert.False(window.IsVisible);
        }
        finally { if (window.IsVisible) window.CloseForGood(); repeat.CloseForGood(); (Animations.User, BusyGarden.Motion.RayMotion.Current.System) = previous; }
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)] // No place near the clock.
    public async Task FramedWindowEndsAsWantedLast(bool animated) => await Ui.Run(async () =>
    {
        var previous = (Animations.User, BusyGarden.Motion.RayMotion.Current.System);
        (Animations.User, BusyGarden.Motion.RayMotion.Current.System) = (animated, true);
        var sign = new FlowerSign { Width = 34, Height = 34 };
        var window = new Window { Left = -20000, Top = 0, Width = 400, Height = 240, ShowActivated = false, ShowInTaskbar = false, Content = sign };
        WindowFrame.Follow(window);
        Rect? Near() => null;
        async Task Rest() { for (var i = 0; i < 100 && FrameFlight.Flying(window); i++) await Task.Delay(20); await Dispatcher.Yield(DispatcherPriority.ApplicationIdle); }
        try
        {
            _ = FrameFlight.Open(window, sign, Near);
            await Rest();
            Assert.True(window.IsVisible);
            _ = FrameFlight.Hide(window, sign, Near);
            await Rest();
            Assert.False(window.IsVisible);
            _ = FrameFlight.Open(window, sign, Near);
            _ = FrameFlight.Hide(window, sign, Near);
            _ = FrameFlight.Open(window, sign, Near);
            await Rest();
            Assert.True(window.IsVisible);
        }
        finally { window.Close(); (Animations.User, BusyGarden.Motion.RayMotion.Current.System) = previous; }
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ProgramShowsItsWindowOnceAndWaits(bool animated) => await Ui.Run(async () =>
    {
        var previous = (Animations.User, BusyGarden.Motion.RayMotion.Current.System);
        (Animations.User, BusyGarden.Motion.RayMotion.Current.System) = (animated, true);
        var sign = new FlowerSign { Width = 34, Height = 34 };
        var window = new Window { Left = -20000, Top = 0, Width = 400, Height = 240, ShowActivated = false, ShowInTaskbar = false, Content = sign };
        var shown = 0;
        try
        {
            await Assert.ThrowsAsync<KeyNotFoundException>(async () => await FrameFlight.Open(window, sign, () => null, "no-such-icon"));
            await FrameFlight.Open(window, sign, () => null, show: () => { shown++; window.Show(); });
            Assert.True(window.IsVisible);
            Assert.Equal(1, shown);
            await FrameFlight.Hide(window, sign, () => null);
            Assert.False(window.IsVisible);
            await Assert.ThrowsAsync<InvalidOperationException>(async () => await FrameFlight.Open(window, sign, () => null, show: () => throw new InvalidOperationException()));
            await FrameFlight.Open(window, sign, () => null);
            Assert.True(window.IsVisible);
            Assert.Equal(1, shown);
        }
        finally { window.Close(); (Animations.User, BusyGarden.Motion.RayMotion.Current.System) = previous; }
    });

    [Fact]
    public void FlowerStaysAboveThePictureOfTheWindow() => Ui.Run(() =>
    {
        var window = new Window { Left = -20000, Top = 0, Width = 400, Height = 240, ShowActivated = false, ShowInTaskbar = false };
        var layer = new SceneLayer();
        window.Show();
        try
        {
            using var panel = new FlightPanel(System.Windows.Media.Colors.White, System.Windows.Media.Colors.Gray, new System.Windows.Interop.WindowInteropHelper(window).Handle);
            panel.Move(new Rect(-20000, 0, 300, 200), 1);
            layer.Present(new Rect(-20000, 0, 48, 48));
            panel.Move(new Rect(-20000, 0, 200, 100), 1);
            var flower = new System.Windows.Interop.WindowInteropHelper(layer).Handle;
            var above = panel.Handle;
            while (above != IntPtr.Zero && above != flower) above = GetWindow(above, 3);
            Assert.Equal(flower, above);
        }
        finally { layer.Close(); window.Close(); }
    });

    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr window, uint where);

    [Fact]
    public void PanelNeverTakesInput() => Ui.Run(() =>
    {
        using var panel = new FlightPanel(System.Windows.Media.Colors.White, System.Windows.Media.Colors.Gray);
        panel.Move(new Rect(-20000, 0, 300, 200), .5);
        panel.Move(new Rect(-20000, 0, .2, .2), 0);
        using var second = new FlightPanel(System.Windows.Media.Colors.Black, System.Windows.Media.Colors.Gray);
    });

    [Fact]
    public void HintFramesRenderWithoutWindow() => Ui.Run(() =>
    {
        foreach (var progress in new[] { 0d, .5, 1 })
        {
            var hint = TextHint.Preview("old", "new", progress);
            hint.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            hint.Arrange(new Rect(hint.DesiredSize));
            var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap((int)Math.Ceiling(hint.ActualWidth),
                (int)Math.Ceiling(hint.ActualHeight), 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
            bitmap.Render(hint);
            Assert.True(bitmap.PixelWidth > 0);
        }
    });

    [Fact]
    public void TextHeroReturnsAndCanStartAgain()
    {
        var policy = new RayMotion();
        var hero = new TextHeroMotion(policy);
        hero.Fix(new(0, 0), new(10, 10), new(20, 10), 0);
        Assert.Equal("летит", hero.Frame(0).Hero.State);
        Assert.Equal("работает", hero.Frame(Timings.Get("flight").Seconds).Hero.State);
        hero.Fix(new(0, 0), new(40, 10), new(50, 10), 1);
        Assert.Equal("летит", hero.Frame(1).Hero.State);
        Assert.Equal("дома", hero.Frame(10).Hero.State);
        policy.User = false;
        hero.Fix(new(0, 0), new(10, 10), new(20, 10), 12);
        Assert.Equal("дома", hero.Frame(12).Hero.State);
        Assert.Equal(1, hero.Frame(12).WordFraction);
    }
}
