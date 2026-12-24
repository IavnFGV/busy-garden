using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Shapes;

namespace BusyGarden.Wpf;

/// <summary>One line of the menu near the clock.</summary>
public sealed record TrayMenuItem(string Text, Action Chosen)
{
    /// <summary>The name of an icon, as in Sign.Icon.</summary>
    public string? Icon { get; init; }
    public bool Enabled { get; init; } = true;

    /// <summary>Not null puts a dot beside the text; the words are for the screen reader, like «есть новая версия».</summary>
    public string? Dot { get; init; }

    /// <summary>A line above it.</summary>
    public bool Separated { get; init; }
}

/// <summary>
/// The small window over the icon near the clock. It hides when the user clicks elsewhere or presses Esc.
/// It opens without the keyboard: Windows closes the flyout of hidden icons when another window takes it.
/// </summary>
public partial class TrayMenu : Window
{
    private readonly List<Button> buttons = [];
    private IReadOnlyList<TrayMenuItem> items = [];
    private Vector slide = new(0, 16);
    private TrayMenuWatch? watch;
    private bool moving, closeRequested, ending;
    private long hidden;

    /// <summary>The mouse or the keyboard has come to an item: a program with heavy windows may get this one ready.</summary>
    public event Action<TrayMenuItem>? Near;

    /// <summary>Where the item of Near or of the action is, in pixels of the screen, to fly a window out of it. The icon is empty when the item has none.</summary>
    public (Rect Item, Rect Icon) Place { get; private set; } = (Rect.Empty, Rect.Empty);

    /// <summary>Open and standing still.</summary>
    public bool Ready => IsVisible && !moving;

    public TrayMenu(string name)
    {
        InitializeComponent();
        Title = NameText.Text = name;
        IsVisibleChanged += (_, _) =>
        {
            watch?.Dispose();
            watch = IsVisible && !Unwatched ? new TrayMenuWatch(this, () => Dispatcher.InvokeAsync(Dismiss), Pressed) : null;
        };
    }

    /// <summary>For pictures of the menu: a click anywhere else on the computer does not close it.</summary>
    public bool Unwatched { get; init; }

    /// <summary>The flower of the program, as large as in the header of a window. It comes to life under the mouse by itself.</summary>
    public object? Sign
    {
        get => SignPlace.Content;
        set
        {
            if (value is FlowerSign flower) flower.BloomOnHover = true;
            SignPlace.Content = value;
            SignPlace.Visibility = Visible(value != null);
        }
    }

    /// <summary>The main action first, then windows and settings, «Выйти» at the end.</summary>
    public IReadOnlyList<TrayMenuItem> Items
    {
        get => items;
        set
        {
            var focused = buttons.FindIndex(button => button.IsKeyboardFocused);
            foreach (var old in buttons) (old.Content as Panel)?.Children.Clear(); // An icon may move to its new button.
            items = value;
            buttons.Clear();
            List.Children.Clear();
            foreach (var item in items) Add(item);
            if (focused >= 0 && focused < buttons.Count) buttons[focused].Focus();
        }
    }

    /// <summary>What is going on now. Null hides the box: «nothing is happening» tells nothing.</summary>
    public void SetState(string? text, string? note = null)
    {
        StateText.Say(text ?? "");
        StateNote.Say(note ?? "");
        StateBox.Visibility = Visible(text != null);
        StateNote.Visibility = Visible(note != null);
    }

    /// <summary>Opens beside the icon, or closes the open menu: a second click on the icon.</summary>
    /// <param name="icon">TrayIcon.Bounds(); null puts the menu at the pointer.</param>
    public async void Toggle(System.Drawing.Rectangle? icon)
    {
        // The press on the icon has closed the menu before the icon tells about the click.
        if (IsVisible || Environment.TickCount64 - hidden < 300) Dismiss();
        else await Open(icon ?? Screens.Cursor());
    }

    internal async Task Open(System.Drawing.Rectangle icon)
    {
        if (moving) return;
        moving = true;
        closeRequested = false;
        try
        {
            var animate = Animations.Allowed;
            Card.Opacity = animate ? 0 : 1;
            Screens.NoActivate(this, true);
            Show();
            slide = Screens.PlaceBeside(this, icon);
            if (animate) await Animations.Slide(Card, slide, default, 1, "tray-open");
        }
        finally { moving = false; }
        if (closeRequested) Dismiss();
        else if (IsVisible) buttons.Find(button => button.IsEnabled)?.Focus();
    }

    public async void Dismiss()
    {
        if (!IsVisible) return;
        if (moving) { closeRequested = true; return; }
        moving = true;
        hidden = Environment.TickCount64;
        try
        {
            if (Animations.Allowed) await Animations.Slide(Card, default, slide, 0, "tray-close");
            Hide();
        }
        finally { moving = false; }
    }

    /// <summary>For the end of the program; Alt+F4 only hides the menu.</summary>
    public void CloseForGood()
    {
        ending = true;
        Close();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (ending) return;
        e.Cancel = true;
        Dispatcher.InvokeAsync(Dismiss);
    }

    private void Add(TrayMenuItem item)
    {
        var row = new DockPanel();
        if (item.Dot != null)
        {
            var dot = new Ellipse { Width = 8, Height = 8, Margin = new Thickness(8, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center };
            dot.SetResourceReference(Shape.FillProperty, "Accent");
            DockPanel.SetDock(dot, Dock.Right);
            row.Children.Add(dot);
        }
        var icon = item.Icon is { } name ? new MenuIconView { Icon = name, Width = Wpf.Sign.Size, Height = Wpf.Sign.Size, Margin = new Thickness(0, 0, 8, 0) } : null;
        if (icon != null) row.Children.Add(icon);
        row.Children.Add(new TextBlock { Text = item.Text, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
        var button = new Button { Content = row, IsEnabled = item.Enabled, HorizontalContentAlignment = HorizontalAlignment.Stretch, Margin = new Thickness(0, 0, 0, 2) };
        AutomationProperties.SetName(button, item.Dot == null ? item.Text : $"{item.Text}, {item.Dot}");
        void Locate() => Place = (SceneLayer.Bounds(button), icon == null ? Rect.Empty : SceneLayer.Bounds(icon));
        void Come()
        {
            if (!Ready || !button.IsEnabled || Near == null) return;
            Locate();
            Near(item);
        }
        button.MouseEnter += (_, _) => Come();
        button.GotKeyboardFocus += (_, _) => Come();
        button.Click += (_, _) =>
        {
            if (moving) return;
            Locate(); // While it is still on the screen.
            hidden = Environment.TickCount64;
            Hide(); // At once: the action opens a window of its own.
            item.Chosen();
        };
        if (item.Separated)
        {
            var line = new Border { Height = 1, Margin = new Thickness(4, 4, 4, 6) };
            line.SetResourceReference(Border.BackgroundProperty, "Line");
            List.Children.Add(line);
        }
        buttons.Add(button);
        List.Children.Add(button);
    }

    /// <summary>A key pressed while another window has the keyboard. The first useful one gives it to the menu.</summary>
    private bool Pressed(int key)
    {
        const int tab = 0x09, enter = 0x0D, escape = 0x1B, space = 0x20, left = 0x25, down = 0x28;
        if (IsActive || !IsVisible) return false;
        if (key == escape)
        {
            Dispatcher.InvokeAsync(Dismiss);
            return true;
        }
        if (key is tab or enter or space or >= left and <= down)
        {
            // Taken before Windows delivers this key, so the menu itself gets it.
            Screens.NoActivate(this, false);
            Activate();
        }
        return false;
    }

    private void Key(object sender, KeyEventArgs e)
    {
        var step = e.Key switch
        {
            System.Windows.Input.Key.Up or System.Windows.Input.Key.Left => -1,
            System.Windows.Input.Key.Down or System.Windows.Input.Key.Right => 1,
            _ => 0,
        };
        if (e.Key == System.Windows.Input.Key.Escape) Dismiss();
        else if (step == 0) return;
        else Step(step);
        e.Handled = true;
    }

    /// <summary>Goes around and past what cannot be chosen.</summary>
    internal void Step(int step)
    {
        var free = buttons.Where(button => button.IsEnabled).ToList();
        if (free.Count == 0) return;
        var at = free.FindIndex(button => button.IsKeyboardFocused);
        free[at < 0 ? step > 0 ? 0 : free.Count - 1 : (at + step + free.Count) % free.Count].Focus();
    }

    private void Away(object? sender, EventArgs e) => Dismiss();

    private static Visibility Visible(bool visible) => visible ? Visibility.Visible : Visibility.Collapsed;
}
