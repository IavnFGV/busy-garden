using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;

namespace BusyGarden.Wpf;

/// <summary>
/// A plain rounded panel over all windows, moved by Windows itself. A see-through window of WPF is drawn again in every frame,
/// and for a window over a whole wide screen that is too slow. It never takes the keyboard or the mouse.
/// </summary>
internal sealed class FlightPanel : IDisposable
{
    private const uint NoActivation = 0x0010, ShowIt = 0x0040;
    private static readonly string Class = "BusyGardenFlight" + Environment.ProcessId;
    private static ushort registered;
    private readonly IntPtr handle, brush;

    /// <param name="line">The border, as in the window that flies.</param>
    internal FlightPanel(Color fill, Color line)
    {
        if (registered == 0)
        {
            var look = new WindowClass
            {
                Size = Marshal.SizeOf<WindowClass>(), Style = 3, // Painted whole after every change of the size.
                Procedure = NativeLibrary.GetExport(NativeLibrary.Load("user32.dll"), "DefWindowProcW"), Instance = GetModuleHandle(null), Name = Class,
            };
            registered = RegisterClassEx(ref look);
        }
        // Layered, passes clicks through, no button in the taskbar, not activated, topmost.
        handle = CreateWindowEx(0x080800A8, Class, "", 0x80000000, 0, 0, 0, 0, IntPtr.Zero, IntPtr.Zero, GetModuleHandle(null), IntPtr.Zero);
        if (handle == IntPtr.Zero) throw new InvalidOperationException("No panel for the flight.");
        brush = CreateSolidBrush(ColorRef(fill));
        SetClassLongPtr(handle, -10, brush);
        SetLayeredWindowAttributes(handle, 0, 255, 2);
        Set(33, 2); // Round corners; Windows 10 has none, as the window itself there.
        Set(34, ColorRef(line));
        Set(3, 1); // Windows does not add its own fading.
    }

    internal void Move(Rect pixels, double opacity)
    {
        SetLayeredWindowAttributes(handle, 0, (byte)Math.Round(255 * Math.Clamp(opacity, 0, 1)), 2);
        SetWindowPos(handle, new IntPtr(-1), (int)Math.Round(pixels.X), (int)Math.Round(pixels.Y),
            Math.Max(1, (int)Math.Round(pixels.Width)), Math.Max(1, (int)Math.Round(pixels.Height)), NoActivation | ShowIt);
        UpdateWindow(handle);
    }

    public void Dispose()
    {
        SetClassLongPtr(handle, -10, IntPtr.Zero);
        DestroyWindow(handle);
        DeleteObject(brush);
    }

    private void Set(int attribute, int value) => DwmSetWindowAttribute(handle, attribute, ref value, sizeof(int));
    private static int ColorRef(Color color) => color.R | color.G << 8 | color.B << 16;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WindowClass
    {
        public int Size, Style;
        public IntPtr Procedure;
        public int ClassExtra, WindowExtra;
        public IntPtr Instance, Icon, Cursor, Background;
        public string? Menu;
        public string Name;
        public IntPtr SmallIcon;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern ushort RegisterClassEx(ref WindowClass look);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateWindowEx(uint extended, string name, string title, uint style, int x, int y, int width, int height, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr value);
    [DllImport("user32.dll")] private static extern bool DestroyWindow(IntPtr window);
    [DllImport("user32.dll")] private static extern bool UpdateWindow(IntPtr window);
    [DllImport("user32.dll")] private static extern bool SetLayeredWindowAttributes(IntPtr window, int key, byte alpha, uint flags);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll")] private static extern IntPtr SetClassLongPtr(IntPtr window, int index, IntPtr value);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr GetModuleHandle(string? name);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateSolidBrush(int color);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr item);
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
}
