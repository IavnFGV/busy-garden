using System.Drawing;
using System.Windows;
using Size = System.Drawing.Size;

namespace Palisadnik.Wpf;

internal static class MenuPlacement
{
    /// <summary>From the pointer on; to the other side of it only when there is no room.</summary>
    internal static double Axis(double anchor, double opposite, double size, double start, double end) =>
        Math.Clamp(anchor + size <= end ? anchor : opposite - size, start, Math.Max(start, end - size));
}

internal static class TrayPlacement
{
    /// <summary>
    /// Over the icon near the clock, its right edge in line with the icon. The taskbar may stand on any side,
    /// so the menu goes to whichever side of the icon has room, and never leaves the work area.
    /// </summary>
    internal static Rectangle Beside(Rectangle icon, Rectangle work, Size size, int gap)
    {
        var (width, height) = (Math.Min(size.Width, work.Width), Math.Min(size.Height, work.Height));
        var (x, y) = Side(icon, work) switch
        {
            Edge.Bottom => (icon.Right - width, work.Bottom - gap - height),
            Edge.Top => (icon.Right - width, work.Top + gap),
            Edge.Right => (work.Right - gap - width, icon.Bottom - height),
            Edge.Left => (work.Left + gap, icon.Bottom - height),
            _ => (icon.Right - width, icon.Top - gap - height), // The icon is in the flyout of hidden ones.
        };
        return new(Math.Clamp(x, work.Left, work.Right - width), Math.Clamp(y, work.Top, work.Bottom - height), width, height);
    }

    /// <summary>Like the flyouts of Windows 11: the menu slides in from the side of the taskbar.</summary>
    internal static Vector Slide(Rectangle icon, Rectangle work)
    {
        const double step = 16;
        return Side(icon, work) switch
        {
            Edge.Top => new(0, -step),
            Edge.Right => new(step, 0),
            Edge.Left => new(-step, 0),
            _ => new(0, step), // The flyout of hidden icons opens over a taskbar at the bottom.
        };
    }

    private enum Edge { None, Bottom, Top, Right, Left }

    private static Edge Side(Rectangle icon, Rectangle work) =>
        icon.Top >= work.Bottom - 1 ? Edge.Bottom : icon.Bottom <= work.Top + 1 ? Edge.Top
        : icon.Left >= work.Right - 1 ? Edge.Right : icon.Right <= work.Left + 1 ? Edge.Left : Edge.None;
}
