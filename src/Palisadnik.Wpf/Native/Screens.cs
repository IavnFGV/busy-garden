using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Rectangle = System.Drawing.Rectangle;
using Size = System.Drawing.Size;

namespace Palisadnik.Wpf;

/// <summary>Places in pixels of the screen. WPF counts in points of one monitor, and there may be several.</summary>
internal static class Screens
{
    private const uint NoSize = 0x0001, NoZOrder = 0x0004, NoActivation = 0x0010;
    private const int Style = -16, ExtendedStyle = -20;

    internal static Rectangle? WorkArea(System.Drawing.Point pixel)
    {
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        return GetMonitorInfo(MonitorFromPoint(new(pixel.X, pixel.Y), 2), ref info) ? info.Work.Rectangle : null;
    }

    /// <summary>Puts the menu next to the icon near the clock. Returns the side it slides in from.</summary>
    internal static Vector PlaceBeside(Window window, Rectangle icon)
    {
        var handle = new WindowInteropHelper(window).Handle;
        var middle = new NativePoint(icon.X + icon.Width / 2, icon.Y + icon.Height / 2);
        var monitor = MonitorFromPoint(middle, 2);
        if (WorkArea(new(middle.X, middle.Y)) is not { } work) return new(0, 16);
        // Move onto that monitor first, so WPF takes its DPI before the size is measured.
        if (MonitorFromWindow(handle, 2) != monitor) SetWindowPos(handle, IntPtr.Zero, icon.X, icon.Y, 0, 0, NoZOrder | NoActivation | NoSize);
        window.UpdateLayout();
        var scale = GetDpiForWindow(handle) / 96.0;
        var size = new Size((int)Math.Round(window.ActualWidth * scale), (int)Math.Round(window.ActualHeight * scale));
        var place = TrayPlacement.Beside(icon, work, size, (int)Math.Round(12 * scale));
        SetWindowPos(handle, IntPtr.Zero, place.X, place.Y, 0, 0, NoZOrder | NoActivation | NoSize);
        return TrayPlacement.Slide(icon, work);
    }

    /// <summary>A click does not activate such a window, and it does not take the keyboard from the window in use.</summary>
    internal static void NoActivate(Window window, bool on) => Change(window, ExtendedStyle, 0x08000000, on);

    internal static void PassThrough(Window window, bool on) => Change(window, ExtendedStyle, 0x20, on);

    internal static bool OnScreen(Rect pixels)
    {
        if (pixels.IsEmpty || pixels.Width <= 0 || pixels.Height <= 0) return false;
        return MonitorFromPoint(new((int)(pixels.X + pixels.Width / 2), (int)(pixels.Y + pixels.Height / 2)), 0) != IntPtr.Zero;
    }

    internal static void Place(Window window, Rect pixels)
    {
        var handle = new WindowInteropHelper(window).EnsureHandle();
        SetWindowPos(handle, IntPtr.Zero, (int)Math.Floor(pixels.X), (int)Math.Floor(pixels.Y),
            (int)Math.Ceiling(pixels.Width), (int)Math.Ceiling(pixels.Height), NoZOrder | NoActivation);
    }

    /// <summary>A window with a shadow of its own looks wrong when Windows stretches it over the whole screen.</summary>
    internal static void NoMaximize(Window window) => Change(window, Style, 0x00010000, false);

    private static void Change(Window window, int index, long bit, bool on)
    {
        var handle = new WindowInteropHelper(window).EnsureHandle();
        var style = (long)GetWindowLongPtr(handle, index);
        SetWindowLongPtr(handle, index, (IntPtr)(on ? style | bit : style & ~bit));
    }

    internal static Rectangle Cursor() => GetCursorPos(out var point) ? new(point.X - 12, point.Y - 12, 24, 24) : default;

    [StructLayout(LayoutKind.Sequential)] private readonly record struct NativePoint(int X, int Y);

    [StructLayout(LayoutKind.Sequential)]
    internal struct NativeRect
    {
        public int Left, Top, Right, Bottom;
        public readonly Rectangle Rectangle => Rectangle.FromLTRB(Left, Top, Right, Bottom);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int Size;
        public NativeRect Screen, Work;
        public uint Flags;
    }

    [DllImport("user32.dll")] private static extern bool GetCursorPos(out NativePoint point);
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromPoint(NativePoint point, uint flags);
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Auto)] private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);
    [DllImport("user32.dll")] private static extern uint GetDpiForWindow(IntPtr window);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll")] private static extern IntPtr GetWindowLongPtr(IntPtr window, int index);
    [DllImport("user32.dll")] private static extern IntPtr SetWindowLongPtr(IntPtr window, int index, IntPtr value);
}
