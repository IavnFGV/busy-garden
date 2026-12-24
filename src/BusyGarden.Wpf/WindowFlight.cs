using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using BusyGarden.Motion;
using BusyGarden.Motion.Data;

namespace BusyGarden.Wpf;

public static class WindowFlight
{
    private sealed record Origin(WeakReference<FrameworkElement>? Element, Rect Pixels, string? Icon, Func<Rect?>? Live = null)
    {
        internal Rect Resolve() => Live != null ? Live() ?? Rect.Empty : Element == null ? Pixels :
            Element.TryGetTarget(out var element) && element.IsVisible && PresentationSource.FromVisual(element) != null
                ? SceneLayer.Bounds(element) : Rect.Empty;

        internal FlightBox SignBox(Rect source)
        {
            if (Element?.TryGetTarget(out var element) == true && FindIcon(element) is { IsVisible: true } icon &&
                PresentationSource.FromVisual(icon) != null) return Box(SceneLayer.Bounds(icon));
            return FlightMotion.IconIn(Box(source));
        }
    }

    private sealed class Journey(BusyGardenWindow window, Origin origin)
    {
        internal readonly CancellationTokenSource Stop = new();
        internal readonly BusyGardenWindow Window = window;
        internal readonly Origin Origin = origin;
        internal bool Closing;
    }

    private static readonly ConditionalWeakTable<BusyGardenWindow, Origin> Origins = new();
    private static Journey? active;
    private static BusyGardenWindow? finishing;

    public static void Open(BusyGardenWindow window, FrameworkElement from) =>
        Open(window, new Origin(new(from), Rect.Empty, Sign.GetIcon(from) ?? FindIcon(from)?.Icon));

    public static void Open(BusyGardenWindow window, Rect from) => Open(window, new Origin(null, from, null));
    public static void Open(BusyGardenWindow window, System.Drawing.Rectangle from) => Open(window, new Rect(from.X, from.Y, from.Width, from.Height));
    public static void Open(BusyGardenWindow window, Func<Rect?> from) => Open(window, new Origin(null, Rect.Empty, null, from));

    private static async void Open(BusyGardenWindow window, Origin origin)
    {
        window.AppearOnShow = false;
        window.Sign ??= new FlowerSign();
        if (active is { } running && (running.Window == window || running.Origin == origin ||
            running.Origin.Element?.TryGetTarget(out var a) == true && origin.Element?.TryGetTarget(out var b) == true && a == b)) return;
        if (window.IsVisible) { window.Activate(); return; }
        Origins.Remove(window);
        Origins.Add(window, origin);
        if (active != null || !Animations.Allowed) { window.Show(); if (window.ShowActivated) window.Activate(); return; }

        var journey = new Journey(window, origin);
        active = journey;
        var opacity = window.Opacity;
        var showActivated = window.ShowActivated;
        var prepared = Environment.TickCount64;
        var closed = false;
        void Closed(object? sender, EventArgs e) { closed = true; journey.Stop.Cancel(); }
        void OnInput(object sender, PreProcessInputEventArgs e)
        {
            if (window.CloseOnEscape && e.StagingItem.Input is KeyEventArgs { Key: Key.Escape, IsDown: true } key)
            { key.Handled = true; journey.Closing = true; journey.Stop.Cancel(); }
        }
        window.Closed += Closed;
        InputManager.Current.PreProcessInput += OnInput;
        try
        {
            var source = origin.Resolve();
            window.Opacity = 0;
            window.ShowActivated = false;
            window.Show();
            Screens.PassThrough(window, true);
            await window.Dispatcher.InvokeAsync(window.UpdateLayout, DispatcherPriority.ApplicationIdle);
            if (!closed && !journey.Stop.IsCancellationRequested && FlightPreparation.IsFresh(prepared, Environment.TickCount64))
                await Fly(window, origin, source, false, journey.Stop.Token);
        }
        catch (Exception) { }
        finally
        {
            InputManager.Current.PreProcessInput -= OnInput;
            window.Closed -= Closed;
            active = null;
            if (!closed)
            {
                window.ShowActivated = showActivated;
                if (window.IsVisible) Screens.PassThrough(window, false);
                if (journey.Closing) FinishClose(window, opacity);
                else { window.Opacity = opacity; if (!window.IsVisible) window.Show(); if (showActivated) window.Activate(); }
            }
            journey.Stop.Dispose();
        }
    }

    public static void Close(BusyGardenWindow window) => window.Close();

    internal static bool InterceptClose(BusyGardenWindow window)
    {
        if (finishing == window || !Origins.TryGetValue(window, out var origin)) return false;
        if (active?.Window == window)
        {
            active.Closing = true;
            active.Stop.Cancel();
            return true;
        }
        if (!Animations.Allowed || active != null || !window.IsVisible) return false;
        var journey = new Journey(window, origin) { Closing = true };
        active = journey;
        window.Dispatcher.BeginInvoke(() => Return(journey));
        return true;
    }

    private static async void Return(Journey journey)
    {
        var window = journey.Window;
        if (!window.IsVisible)
        {
            active = null;
            journey.Stop.Dispose();
            return;
        }
        var opacity = window.Opacity;
        var closed = false;
        void Closed(object? sender, EventArgs e) { closed = true; journey.Stop.Cancel(); }
        window.Closed += Closed;
        try
        {
            var source = journey.Origin.Resolve();
            if (!Screens.OnScreen(source))
                await SceneLayer.Animate("appear", p => window.Opacity = opacity * (1 - p), journey.Stop.Token);
            else
            {
                window.Opacity = 0;
                Screens.PassThrough(window, true);
                await Fly(window, journey.Origin, source, true, journey.Stop.Token);
            }
        }
        catch (Exception) { }
        finally
        {
            window.Closed -= Closed;
            active = null;
            if (!closed)
            {
                Screens.PassThrough(window, false);
                FinishClose(window, opacity);
            }
            journey.Stop.Dispose();
        }
    }

    private static void FinishClose(BusyGardenWindow window, double opacity)
    {
        finishing = window;
        try { window.Close(); }
        finally
        {
            finishing = null;
            window.Dispatcher.BeginInvoke(DispatcherPriority.Input, () => window.Opacity = opacity);
        }
    }

    private static async Task Fly(BusyGardenWindow window, Origin origin, Rect source, bool reverse, CancellationToken token)
    {
        if (!Screens.OnScreen(source) || RayView.GetFlower(window) is not { } flower) return;
        var target = SceneLayer.Bounds(window);
        var dpi = VisualTreeHelper.GetDpi(window);
        target.Inflate(-BusyGardenWindow.Shade * dpi.DpiScaleX, -BusyGardenWindow.Shade * dpi.DpiScaleY);
        var sign = window.FlightSign is { } element ? SceneLayer.Bounds(element) : target;
        var bounds = Rect.Union(source, target);
        bounds.Inflate(FlightMotion.SignLift, FlightMotion.SignLift);
        var layer = new SceneLayer { Look = window };
        var painter = new RayPainter();
        var size = Math.Min(sign.Width, sign.Height) / dpi.DpiScaleX;
        var home = RaySignShape.Of(flower, size < 48 ? flower.IconRays : flower.RaysFor(size));
        var icon = origin.Icon == null ? null : Icons.Get(origin.Icon);
        var lantern = Lantern.Of(flower) is { } light && (origin.Icon == null || light.Knows(Icons.Get(origin.Icon))) ? light : null;
        var pose = (window.Sign as FlowerSign)?.Stage?.At(System.Diagnostics.Stopwatch.GetTimestamp() / (double)System.Diagnostics.Stopwatch.Frequency) is { Loading: null } scene ? scene.Pose : LanternPose.Lit;
        var lanterns = new LanternPainter();
        var landing = window.Sign is MenuIconView { Icon: { } id } ? Icons.Get(id) : null;
        var sourceSign = origin.SignBox(source);
        try
        {
            layer.Present(bounds);
            await SceneLayer.Animate("flight", p =>
            {
                var t = reverse ? 1 - p : p;
                var frame = FlightMotion.At(Box(source), Box(target), Box(sign), t, sourceSign);
                var rays = t < .5 && icon != null ? MenuIconMorph.Frame(flower, icon, FlightMotion.MenuMorph(t)) :
                    t >= .5 && landing != null ? MenuIconMorph.Frame(flower, landing, FlightMotion.MenuMorph(1 - t)) : home;
                layer.Draw(canvas =>
                {
                    canvas.PushOpacity(frame.WindowOpacity);
                    canvas.DrawRoundedRectangle(SceneLayer.BrushFor("Surface", window), new Pen(SceneLayer.BrushFor("Line", window), 1), RectOf(frame.Window), 8, 8);
                    canvas.Pop();
                    if (lantern != null && landing == null)
                    {
                        Fly(canvas, RectOf(frame.Sign), t);
                        return;
                    }
                    painter.Draw(canvas, RectOf(frame.Sign), rays, layer.Palette, SceneLayer.ColorFor((t < .5 ? icon : landing)?.Color?.ToString() ?? "Ink", window), finest: RayPainter.Finest(rays.Length));
                });
            }, token);
        }
        finally { layer.Close(); }

        // The icon opens into the lantern in the first half of the way, in the second it takes the size it has in the header.
        void Fly(DrawingContext canvas, Rect box, double t)
        {
            var (first, second, hero) = layer.Palette;
            var colors = new LanternPainter.Colors(first, second, hero, SceneLayer.ColorFor("Ink", window), flower.Lantern!);
            var middle = new Point(box.X + box.Width / 2, box.Y + box.Height / 2);
            if (icon == null) lanterns.Sign(canvas, box, lantern, new(pose), colors);
            else if (t < .5) lanterns.Draw(canvas, middle, box.Width / 2, lantern.Icon(icon, FlightMotion.MenuMorph(t), pose, size), colors, 1 - (1 - pose.Light) * t * 2, 1 - FlightMotion.MenuMorph(t));
            else lanterns.Land(canvas, box, lantern, pose, colors, RaySignShape.Smooth(t * 2 - 1), size);
        }
    }

    private static FlightBox Box(Rect rect) => new(rect.X, rect.Y, rect.Width, rect.Height);
    private static Rect RectOf(FlightBox box) => new(box.X, box.Y, box.Width, box.Height);

    private static MenuIconView? FindIcon(DependencyObject element)
    {
        if (element is MenuIconView icon) return icon;
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(element); i++)
            if (FindIcon(VisualTreeHelper.GetChild(element, i)) is { } child) return child;
        return null;
    }
}
