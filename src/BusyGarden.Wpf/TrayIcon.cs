using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Threading;
using BusyGarden.Motion;
using BusyGarden.Motion.Data;

namespace BusyGarden.Wpf;

/// <summary>The icon near the clock. The program gives the picture and the words. A click asks for the menu, a double click for the main window.</summary>
public sealed class TrayIcon : IDisposable
{
    private const int Callback = 0x8001, ContextMenu = 0x7B, Selected = 0x400, KeySelected = 0x401;
    private readonly HwndSource source;
    private readonly HwndSourceHook receive; // The source itself holds it weakly.
    private readonly TrayShell shell;
    private readonly DispatcherTimer retry = new(), frames = new() { Interval = TimeSpan.FromMilliseconds(40) }; // Explorer does not show more.
    private readonly uint taskbarCreated = RegisterWindowMessage("TaskbarCreated");
    private DrawIcon draw;
    private string tip;
    private ILanternStage? stage;
    private IntPtr icon;
    private readonly TrayClicks clicks = new(GetDoubleClickTime());
    private bool disposed;

    /// <summary>A left or a right click, or a key. Both open the same menu.</summary>
    public event Action? MenuAsked;

    /// <summary>A double click: the main window. The menu of the first click is already open or on its way, so close it with TrayMenu.Dismiss().</summary>
    public event Action? OpenAsked;

    /// <param name="tip">Shown under the mouse: the name of the program and what it is doing.</param>
    public TrayIcon(DrawIcon draw, string tip)
    {
        (this.draw, this.tip) = (draw, tip);
        // A hidden window of its own, not a message-only one: those are not told that Explorer has restarted.
        source = new HwndSource(new HwndSourceParameters("BusyGardenTray") { WindowStyle = unchecked((int)0x80000000), ExtendedWindowStyle = 0x80 });
        source.AddHook(receive = Receive);
        shell = new TrayShell(Send);
        retry.Tick += (_, _) => Tell();
        frames.Tick += (_, _) => Frame();
        if (Theme.Current is { } theme) theme.IconChanged += Repaint;
        MakeIcon();
        Tell();
    }

    /// <summary>A new state: other words, and another picture if it is given.</summary>
    public void Update(string tip, DrawIcon? draw = null)
    {
        this.tip = tip;
        if (draw != null) this.draw = draw;
        if (draw != null) Repaint();
        else Tell();
    }

    /// <summary>A lantern shows here what it shows in the windows. While it moves, the icon is drawn again and again; at rest it costs nothing.</summary>
    public void Follow(Flower flower, ILanternStage stage)
    {
        if (this.stage != null) this.stage.Changed -= StageChanged;
        (this.stage, draw) = (stage, LanternPainter.Icon(flower, () => stage.At(Animations.Now).Pose));
        stage.Changed += StageChanged;
        StageChanged();
    }

    internal bool Playing => frames.IsEnabled;

    private void StageChanged()
    {
        if (source.CheckAccess()) Frame();
        else source.Dispatcher.InvokeAsync(Frame);
    }

    private void Frame()
    {
        if (disposed) return;
        // Asked before the picture: the last frame is the one at rest.
        frames.IsEnabled = stage?.Moving(Animations.Now) == true;
        Repaint();
    }

    public void Repaint()
    {
        if (disposed) return;
        MakeIcon();
        shell.Repaint();
        Tell();
    }

    /// <summary>Where the icon is, in pixels; null when Explorer does not say.</summary>
    public System.Drawing.Rectangle? Bounds()
    {
        var id = new NotifyIconIdentifier { Size = Marshal.SizeOf<NotifyIconIdentifier>(), Window = source.Handle, Id = 1 };
        return Shell_NotifyIconGetRect(ref id, out var rect) == 0 && rect.Right > rect.Left && rect.Bottom > rect.Top ? rect.Rectangle : null;
    }

    /// <summary>Takes the icon away. Windows itself leaves the icon of a dead program until the mouse passes over it.</summary>
    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        if (Theme.Current is { } theme) theme.IconChanged -= Repaint;
        if (stage != null) stage.Changed -= StageChanged;
        Send(TrayShell.Delete);
        if (icon != IntPtr.Zero) DestroyIcon(icon);
        if (!source.CheckAccess()) return; // A crash may come from another thread.
        retry.Stop();
        frames.Stop();
        source.Dispose();
    }

    private void Tell()
    {
        if (disposed) return;
        retry.Stop();
        if (shell.Update(tip, DateTime.UtcNow) is not { } wait) return;
        retry.Interval = wait;
        retry.Start();
    }

    private bool Send(uint message)
    {
        if (message != TrayShell.Delete && icon == IntPtr.Zero) return false;
        var data = new NotifyIconData
        {
            Size = Marshal.SizeOf<NotifyIconData>(), Window = source.Handle, Id = 1,
            Flags = 0x01 | 0x02 | 0x04 | 0x80, // Message, icon, tip, show the tip.
            Message = Callback, Icon = icon, Tip = tip.Length < 128 ? tip : tip[..127], Info = "", InfoTitle = "", Version = 4,
        };
        return Shell_NotifyIcon(message, ref data);
    }

    private IntPtr Receive(IntPtr window, int message, IntPtr word, IntPtr data, ref bool handled)
    {
        if (message == taskbarCreated)
        {
            shell.Forget();
            Repaint();
        }
        else if (message == Callback)
        {
            handled = true;
            switch ((int)data & 0xFFFF)
            {
                case Selected:
                    if (clicks.Mouse(Environment.TickCount64)) OpenAsked?.Invoke();
                    else MenuAsked?.Invoke();
                    break;
                case KeySelected:
                    if (clicks.Key(Environment.TickCount64)) MenuAsked?.Invoke();
                    break;
                case ContextMenu:
                    MenuAsked?.Invoke();
                    break;
            }
        }
        return IntPtr.Zero;
    }

    private void MakeIcon()
    {
        var size = Math.Max(16, GetSystemMetricsForDpi(49, GetDpiForSystem())); // Width of a small icon.
        var picture = IconPicture.Png(draw, size);
        var old = icon;
        icon = CreateIconFromResourceEx(picture, (uint)picture.Length, true, 0x00030000, size, size, 0);
        if (old != IntPtr.Zero) DestroyIcon(old); // Explorer keeps a copy.
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NotifyIconData
    {
        public int Size;
        public IntPtr Window;
        public uint Id, Flags, Message;
        public IntPtr Icon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Tip;
        public uint State, StateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Info;
        public uint Version;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string InfoTitle;
        public uint InfoFlags;
        public Guid Guid;
        public IntPtr BalloonIcon;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NotifyIconIdentifier
    {
        public int Size;
        public IntPtr Window;
        public uint Id;
        public Guid Guid;
    }

    [DllImport("shell32.dll")] private static extern int Shell_NotifyIconGetRect(ref NotifyIconIdentifier id, out Screens.NativeRect rect);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern bool Shell_NotifyIcon(uint message, ref NotifyIconData data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern uint RegisterWindowMessage(string name);
    [DllImport("user32.dll")] private static extern IntPtr CreateIconFromResourceEx(byte[] bits, uint size, bool icon, uint version, int width, int height, uint flags);
    [DllImport("user32.dll")] private static extern bool DestroyIcon(IntPtr icon);
    [DllImport("user32.dll")] private static extern uint GetDoubleClickTime();
    [DllImport("user32.dll")] private static extern uint GetDpiForSystem();
    [DllImport("user32.dll")] private static extern int GetSystemMetricsForDpi(int index, uint dpi);
}
