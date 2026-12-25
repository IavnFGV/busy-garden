using System.Runtime.CompilerServices;
using System.Windows;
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
    /// <param name="sign">The flower or the icon in the header.</param>
    /// <param name="icon">The icon of the button or of the menu item that opens the window; it turns into the sign on the way.</param>
    public static void Open(Window window, FrameworkElement sign, Func<Rect?> from, string? icon = null) => Go(window, sign, from, icon, true);

    /// <summary>Hides the window where it has come from.</summary>
    public static void Hide(Window window, FrameworkElement sign, Func<Rect?> to, string? icon = null) => Go(window, sign, to, icon, false);

    /// <summary>The window is on the way: it is already open or already hidden for the user.</summary>
    internal static bool Flying(Window window) => States.TryGetValue(window, out var state) && state.Flying != null;

    private static async void Go(Window window, FrameworkElement sign, Func<Rect?> place, string? icon, bool open)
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
                if (!stop.IsCancellationRequested) await FlightPicture.Fly(new(window, sign, sign), near, FlightMotion.IconIn(FlightPicture.Box(near)), icon, open, stop.Token);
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
}
