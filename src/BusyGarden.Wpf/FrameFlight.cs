using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Threading;
using BusyGarden.Motion;
using BusyGarden.Motion.Data;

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
        internal Action? Show;
        internal CancellationTokenSource? Flying;
        internal Task Ended = Task.CompletedTask;
    }

    private static readonly ConditionalWeakTable<Window, State> States = new();

    /// <summary>Shows and activates the window. During a flight back the window returns at once.</summary>
    /// <param name="from">Pixels of the screen, asked when the flight begins; null is no flight.</param>
    /// <param name="sign">The flower or the icon in the header.</param>
    /// <param name="icon">The icon of the button or of the menu item that opens the window; it turns into the sign on the way.</param>
    /// <param name="iconAt">Where that icon is; without it, at the left of the place.</param>
    /// <param name="show">For a program that does more than Show; the user does not see the window yet.</param>
    /// <returns>The end of the flight, when the window is in its place.</returns>
    public static Task Open(Window window, FrameworkElement sign, Func<Rect?> from, string? icon = null, Rect? iconAt = null, Action? show = null)
    {
        if (icon != null) Icons.Get(icon); // A wrong name is told here, or there would only be no flight.
        States.GetOrCreateValue(window).Show = show;
        return Go(window, sign, from, icon, iconAt, true);
    }

    /// <summary>Hides the window where it has come from.</summary>
    /// <returns>The end of the flight, when the window is hidden, or open again if that was wanted later.</returns>
    public static Task Hide(Window window, FrameworkElement sign, Func<Rect?> to) => Go(window, sign, to, null, null, false);

    /// <summary>The window is on the way: it is already open or already hidden for the user.</summary>
    internal static bool Flying(Window window) => States.TryGetValue(window, out var state) && state.Flying != null;

    private static Task Go(Window window, FrameworkElement sign, Func<Rect?> place, string? icon, Rect? iconAt, bool open)
    {
        var state = States.GetOrCreateValue(window);
        state.Wanted = open;
        if (state.Flying is { } running) { running.Cancel(); return state.Ended; } // It ends with what is wanted last.
        var minimized = window.WindowState == WindowState.Minimized;
        if (!Animations.Allowed || (open ? window.IsVisible && !minimized : !window.IsVisible || minimized)) { Finish(window, state, !window.IsVisible || minimized); return Task.CompletedTask; }
        return state.Ended = Run(window, sign, place, icon, iconAt, open, state);
    }

    private static async Task Run(Window window, FrameworkElement sign, Func<Rect?> place, string? icon, Rect? iconAt, bool open, State state)
    {
        using var stop = state.Flying = new();
        var (closed, showing) = (false, false);
        void Closed(object? sender, EventArgs e) { closed = true; stop.Cancel(); }
        window.Closed += Closed;
        try
        {
            if (place() is { } near && Screens.OnScreen(near))
            {
                if (open)
                {
                    WindowFrame.Hold(window, true);
                    showing = true;
                    Show(window, state);
                    showing = false;
                    window.Activate(); // While Windows still lets the program do it.
                    await window.Dispatcher.InvokeAsync(window.UpdateLayout, DispatcherPriority.Loaded);
                }
                var start = iconAt is { } at ? FlightPicture.Box(at) : FlightMotion.IconIn(FlightPicture.Box(near));
                if (!stop.IsCancellationRequested) await FlightPicture.Fly(new(window, sign, sign), near, start, icon, open, stop.Token);
            }
        }
        catch (Exception) when (!showing) { } // A flight that has failed must not keep the window. An error of the program is not ours to hide.
        finally
        {
            window.Closed -= Closed;
            state.Flying = null;
            if (!closed) Finish(window, state, open);
        }
    }

    // What the program does is done once, whether there is a flight or not.
    private static void Show(Window window, State state)
    {
        var show = state.Show ?? window.Show;
        state.Show = null;
        show();
    }

    /// <param name="fresh">The window was not on the screen, so its picture may be not ready.</param>
    private static void Finish(Window window, State state, bool fresh)
    {
        if (state.Wanted)
        {
            if (fresh && !window.IsVisible) WindowFrame.Hold(window, true);
            try { Show(window, state); }
            finally
            {
                // Input goes after Render: without the wait the window would flash white.
                if (fresh) window.Dispatcher.BeginInvoke(DispatcherPriority.Input, () => { if (state is { Wanted: true, Flying: null }) WindowFrame.Hold(window, false); });
                else WindowFrame.Hold(window, false);
            }
            window.Activate();
            return;
        }
        WindowFrame.Hold(window, true); // Windows would fade it out once more.
        window.Hide();
        window.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () => { if (!Flying(window)) WindowFrame.Hold(window, false); });
    }
}
