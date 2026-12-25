using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using BusyGarden.Motion;
using BusyGarden.Motion.Data;

namespace BusyGarden.Wpf;

/// <summary>What is seen of any flight: the live picture of the window with the sign above it. Who flies and when is decided by FrameFlight and WindowFlight.</summary>
internal static class FlightPicture
{
    /// <param name="Place">Where the sign stands in the header; null is the whole window.</param>
    /// <param name="Sign">The flower or the icon there.</param>
    /// <param name="Shade">The shadow that the window draws inside itself; it does not fly.</param>
    internal sealed record Scene(Window Window, FrameworkElement? Place, object? Sign, double Shade = 0);

    /// <summary>The window must be shown already. It is held back during the flight and, when it opens, is there at the end.</summary>
    /// <param name="near">Pixels of the button or of the icon near the clock.</param>
    /// <param name="start">Where the sign is there.</param>
    /// <param name="icon">The icon of the button; it turns into the sign on the way.</param>
    internal static async Task Fly(Scene scene, Rect near, FlightBox start, string? icon, bool open, CancellationToken token)
    {
        var window = scene.Window;
        if (RayView.GetFlower(window) is not { } flower) return;
        var dpi = VisualTreeHelper.GetDpi(window);
        var whole = SceneLayer.Bounds(window);
        var far = whole;
        if (scene.Shade > 0) far.Inflate(-scene.Shade * dpi.DpiScaleX, -scene.Shade * dpi.DpiScaleY);
        else far = WindowFrame.Bounds(window);
        Rect? part = scene.Shade > 0 ? new Rect(far.X - whole.X, far.Y - whole.Y, far.Width, far.Height) : null;

        var end = scene.Place is { } place ? SceneLayer.Bounds(place) : far;
        var size = Math.Min(end.Width, end.Height) / dpi.DpiScaleX;
        var home = RaySignShape.Of(flower, size < 48 ? flower.IconRays : flower.RaysFor(size));
        var takeoff = icon == null ? null : Icons.Get(icon);
        var landing = scene.Sign is MenuIconView { Icon: { } id } ? Icons.Get(id) : null;
        var live = LiveSign.Of(flower) is { } own && own.Flies(takeoff, landing) ? own : null;
        live?.Update((scene.Sign as FlowerSign)?.Stage, null, RayMotion.Current, Animations.Now);
        var painter = new RayPainter();
        var side = Math.Ceiling(Math.Max(Math.Max(start.Width, start.Height), Math.Max(end.Width, end.Height))) + 8;
        var seen = scene.Place?.Opacity ?? 1;
        void Sign(double opacity) => scene.Place?.SetCurrentValue(UIElement.OpacityProperty, opacity);

        using var panel = new FlightPanel(SceneLayer.ColorFor("Surface", window), WindowFrame.Border(window), new WindowInteropHelper(window).Handle, part);
        var layer = new SceneLayer { Look = window };
        try
        {
            // Its first picture takes several frames to make. The clock starts after it, or the flight would begin with a jump.
            Paint(0);
            await window.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Input);
            if (!open) WindowFrame.Hold(window, true); // Only now the panel stands in its place.
            Sign(0); // It flies above the picture of the window; there must not be two.
            await SceneLayer.Animate("flight", Paint, token);
            if (open && !token.IsCancellationRequested)
            {
                Sign(seen);
                await window.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Input); // The sign is drawn in its place.
                WindowFrame.Hold(window, false);
                await window.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Input); // The window is there before the panel leaves.
            }
        }
        finally { Sign(seen); layer.Close(); }

        void Paint(double p)
        {
            var t = open ? p : 1 - p;
            var frame = FlightMotion.At(Box(near), Box(far), Box(end), t, start);
            panel.Move(RectOf(frame.Window), frame.WindowOpacity);
            var box = RectOf(frame.Sign);
            // One size all the way, or the layer would be made anew in every frame.
            layer.Present(new(Math.Floor(box.X + box.Width / 2 - side / 2), Math.Floor(box.Y + box.Height / 2 - side / 2), side, side));
            layer.Draw(canvas =>
            {
                var ink = SceneLayer.ColorFor((t < .5 ? takeoff : landing)?.Color?.ToString() ?? "Ink", window);
                if (live != null)
                {
                    live.Fly(canvas, box, takeoff, landing, t, size, LiveSign.Look.Of(layer.Palette, SceneLayer.ColorFor("Ink", window)), ink);
                    return;
                }
                var rays = t < .5 && takeoff != null ? MenuIconMorph.Frame(flower, takeoff, FlightMotion.MenuMorph(t)) :
                    t >= .5 && landing != null ? MenuIconMorph.Frame(flower, landing, FlightMotion.MenuMorph(1 - t)) : home;
                painter.Draw(canvas, box, rays, layer.Palette, ink, finest: RayPainter.Finest(rays.Length));
            });
        }
    }

    internal static FlightBox Box(Rect rect) => new(rect.X, rect.Y, rect.Width, rect.Height);
    private static Rect RectOf(FlightBox box) => new(box.X, box.Y, box.Width, box.Height);
}
