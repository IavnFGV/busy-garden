using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using BusyGarden.Motion;

namespace BusyGarden.Wpf;

/// <summary>
/// The flight of a window with the ordinary frame of Windows, such as a large one for work: out of the icon near the clock and back into it.
/// WindowFlight is for the windows of the family.
/// </summary>
public static class FrameFlight
{
    private sealed class State
    {
        internal bool Wanted;
        internal CancellationTokenSource? Flying;
    }

    private static readonly ConditionalWeakTable<Window, State> States = new();

    /// <summary>Shows and activates the window. During a flight back the window returns at once.</summary>
    /// <param name="from">Pixels of the screen, asked when the flight begins; null is no flight.</param>
    /// <param name="sign">The flower in the header.</param>
    public static void Open(Window window, FlowerSign sign, Func<Rect?> from) => Go(window, sign, from, true);

    /// <summary>Hides the window where it has come from.</summary>
    public static void Hide(Window window, FlowerSign sign, Func<Rect?> to) => Go(window, sign, to, false);

    /// <summary>The window is on the way: it is already open or already hidden for the user.</summary>
    internal static bool Flying(Window window) => States.TryGetValue(window, out var state) && state.Flying != null;

    private static async void Go(Window window, FlowerSign sign, Func<Rect?> place, bool open)
    {
        var state = States.GetOrCreateValue(window);
        state.Wanted = open;
        if (state.Flying is { } running) { running.Cancel(); return; } // It ends with what is wanted last.
        if (open == window.IsVisible || !Animations.Allowed || !open && window.WindowState == WindowState.Minimized) { Finish(window, open); return; }

        using var stop = state.Flying = new();
        var closed = false;
        void Closed(object? sender, EventArgs e) { closed = true; stop.Cancel(); }
        window.Closed += Closed;
        try
        {
            if (place() is { } near && Screens.OnScreen(near))
            {
                if (open)
                {
                    WindowFrame.Hold(window, true);
                    window.Show();
                    window.Activate(); // While Windows still lets the program do it.
                    await window.Dispatcher.InvokeAsync(window.UpdateLayout, DispatcherPriority.Loaded);
                }
                if (!stop.IsCancellationRequested) await Fly(window, sign, near, open, stop.Token);
            }
        }
        catch (Exception) { } // A flight that has failed must not keep the window.
        finally
        {
            window.Closed -= Closed;
            state.Flying = null;
            if (!closed) Finish(window, state.Wanted);
        }
    }

    private static void Finish(Window window, bool open)
    {
        if (open)
        {
            window.Show();
            WindowFrame.Hold(window, false);
            window.Activate();
            return;
        }
        WindowFrame.Hold(window, true); // Windows would fade it out once more.
        window.Hide();
        window.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () => { if (!Flying(window)) WindowFrame.Hold(window, false); });
    }

    private static async Task Fly(Window window, FlowerSign sign, Rect near, bool open, CancellationToken token)
    {
        if (RayView.GetFlower(window) is not { } flower) return;
        var far = WindowFrame.Bounds(window);
        var end = SceneLayer.Bounds(sign);
        var size = Math.Min(sign.ActualWidth, sign.ActualHeight);
        var home = RaySignShape.Of(flower, size < 48 ? flower.IconRays : flower.RaysFor(size));
        var live = LiveSign.Of(flower) is { } own && own.Flies(null, null) ? own : null;
        live?.Update(sign.Stage, null, RayMotion.Current, Animations.Now);
        var painter = new RayPainter();
        var start = FlightMotion.IconIn(Box(near));
        var side = Math.Ceiling(Math.Max(Math.Max(start.Width, start.Height), Math.Max(end.Width, end.Height))) + 8;
        using var panel = new FlightPanel(SceneLayer.ColorFor("Surface", window), WindowFrame.Border(window), new WindowInteropHelper(window).Handle);
        var layer = new SceneLayer { Look = window };
        var seen = sign.Opacity;
        try
        {
            // Its first picture takes several frames to make. The clock starts after it, or the flight would begin with a jump.
            Paint(0);
            await window.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Input);
            if (!open) WindowFrame.Hold(window, true); // Only now the panel stands in its place.
            sign.SetCurrentValue(UIElement.OpacityProperty, 0d); // The flower flies above the picture of the window; there must not be two.
            await SceneLayer.Animate("flight", Paint, token);
            if (open && !token.IsCancellationRequested)
            {
                sign.SetCurrentValue(UIElement.OpacityProperty, seen);
                await window.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Input); // The flower is drawn in its place.
                WindowFrame.Hold(window, false);
                await window.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Input); // The window is there before the panel leaves.
            }

            void Paint(double p)
            {
                var t = open ? p : 1 - p;
                var frame = FlightMotion.At(Box(near), Box(far), Box(end), t, start);
                panel.Move(Rect(frame.Window), frame.WindowOpacity);
                var box = Rect(frame.Sign);
                // One size all the way, or the layer would be made anew in every frame.
                layer.Present(new(Math.Floor(box.X + box.Width / 2 - side / 2), Math.Floor(box.Y + box.Height / 2 - side / 2), side, side));
                layer.Draw(canvas =>
                {
                    var ink = SceneLayer.ColorFor("Ink", window);
                    if (live != null) live.Fly(canvas, box, null, null, t, size, LiveSign.Look.Of(layer.Palette, ink), ink);
                    else painter.Draw(canvas, box, home, layer.Palette, ink, finest: RayPainter.Finest(home.Length));
                });
            }
        }
        finally { sign.SetCurrentValue(UIElement.OpacityProperty, seen); layer.Close(); }
    }

    private static FlightBox Box(Rect rect) => new(rect.X, rect.Y, rect.Width, rect.Height);
    private static Rect Rect(FlightBox box) => new(box.X, box.Y, box.Width, box.Height);
}
