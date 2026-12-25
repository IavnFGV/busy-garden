using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using BusyGarden.Motion;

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
                PresentationSource.FromVisual(icon) != null) return FlightPicture.Box(SceneLayer.Bounds(icon));
            return FlightMotion.IconIn(FlightPicture.Box(source));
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
            WindowFrame.Hold(window, true);
            window.ShowActivated = false;
            window.Show();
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
                if (journey.Closing) FinishClose(window);
                else { WindowFrame.Hold(window, false); if (!window.IsVisible) window.Show(); if (showActivated) window.Activate(); }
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
            else await Fly(window, journey.Origin, source, true, journey.Stop.Token);
        }
        catch (Exception) { }
        finally
        {
            window.Closed -= Closed;
            active = null;
            if (!closed)
            {
                WindowFrame.Hold(window, true); // Windows would fade it out once more.
                window.Opacity = opacity;
                FinishClose(window);
            }
            journey.Stop.Dispose();
        }
    }

    private static void FinishClose(BusyGardenWindow window)
    {
        finishing = window;
        try { window.Close(); }
        finally
        {
            finishing = null;
            // After it is hidden. The program may also have refused to close it.
            window.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () => { if (active?.Window != window) WindowFrame.Hold(window, false); });
        }
    }

    private static Task Fly(BusyGardenWindow window, Origin origin, Rect source, bool reverse, CancellationToken token) =>
        Screens.OnScreen(source)
            ? FlightPicture.Fly(new(window, window.FlightSign, window.Sign, BusyGardenWindow.Shade), source, origin.SignBox(source), origin.Icon, !reverse, token)
            : Task.CompletedTask;

    private static MenuIconView? FindIcon(DependencyObject element)
    {
        if (element is MenuIconView icon) return icon;
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(element); i++)
            if (FindIcon(VisualTreeHelper.GetChild(element, i)) is { } child) return child;
        return null;
    }
}
