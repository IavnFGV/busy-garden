using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace BusyGarden.Wpf;

/// <summary>For windows with the ordinary frame of Windows.</summary>
public static class WindowFrame
{
    private const int CloakWindow = 13, DarkMode = 20, BorderColor = 34, CaptionColor = 35, TextColor = 36;

    /// <summary>
    /// Call before the window is shown. The frame takes the colors of the theme instead of the accent of Windows,
    /// and the window stays unseen until its first picture is ready, so a dark one does not flash white.
    /// </summary>
    public static void Follow(Window window)
    {
        void Paint()
        {
            var handle = new WindowInteropHelper(window).Handle;
            if (handle == IntPtr.Zero) return;
            var back = Over(Find(window, "Surface"), Find(window, "Raised"));
            Set(handle, DarkMode, Theme.Current?.Dark == true ? 1 : 0);
            Set(handle, CaptionColor, ColorRef(back)); // Also fills the frame under the client area.
            Set(handle, TextColor, ColorRef(Find(window, "Ink")));
            Set(handle, BorderColor, ColorRef(Over(Find(window, "Line"), back)));
        }
        window.SourceInitialized += (_, _) => Paint();
        HideUntilDrawn(window);
        Paint();
        if (Theme.Current is not { } theme) return;
        theme.Changed += Paint;
        window.Closed += (_, _) => theme.Changed -= Paint;
    }

    internal static void HideUntilDrawn(Window window, Action? loaded = null)
    {
        window.SourceInitialized += (_, _) => Cloak(window, true);
        // Not ContentRendered: it never comes to a window without content. Input goes after Render.
        window.Loaded += (_, _) =>
        {
            loaded?.Invoke(); // An animation begins before the window is seen, or its last picture would show first.
            window.Dispatcher.BeginInvoke(DispatcherPriority.Input, () => Cloak(window, false));
        };
    }

    /// <summary>A cloaked window is drawn but not shown. False when Windows refused.</summary>
    public static bool Cloak(Window window, bool cloak)
    {
        var handle = cloak ? new WindowInteropHelper(window).EnsureHandle() : new WindowInteropHelper(window).Handle;
        return handle != IntPtr.Zero && Set(handle, CloakWindow, cloak ? 1 : 0);
    }

    internal static Color Over(Color top, Color bottom)
    {
        byte Mix(byte a, byte b) => (byte)Math.Round((a * top.A + b * (255 - top.A)) / 255.0);
        return Color.FromRgb(Mix(top.R, bottom.R), Mix(top.G, bottom.G), Mix(top.B, bottom.B));
    }

    private static Color Find(Window window, string key) => window.TryFindResource(key) is SolidColorBrush brush ? brush.Color : Colors.Black;
    private static int ColorRef(Color color) => color.R | color.G << 8 | color.B << 16;
    private static bool Set(IntPtr handle, int attribute, int value) => DwmSetWindowAttribute(handle, attribute, ref value, sizeof(int)) == 0;

    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
}
