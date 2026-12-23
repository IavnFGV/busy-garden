using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Threading;
using BusyGarden.Motion.Data;

namespace BusyGarden.Wpf;

/// <summary>
/// A few words over the icon near the clock, by the table HC: the program has changed its state, or where to find it after the first start.
/// It never takes the keyboard, goes away by itself and at a click.
/// </summary>
public sealed class TrayHint : Window
{
    private readonly TextBlock text = new() { FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap }, note = new() { TextWrapping = TextWrapping.Wrap };
    private readonly ContentPresenter sign = new() { Width = 48, Height = 48, Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
    private readonly Border card = new() { BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Padding = new Thickness(12, 10, 14, 10) };
    private readonly DispatcherTimer rest = new();
    private Vector slide;
    private bool leaving;

    public TrayHint(string name)
    {
        Title = name;
        (Width, SizeToContent, WindowStyle, AllowsTransparency, Background) = (320, SizeToContent.Height, WindowStyle.None, true, System.Windows.Media.Brushes.Transparent);
        (ShowInTaskbar, Topmost, ShowActivated, Focusable, ResizeMode, UseLayoutRounding) = (false, true, false, false, ResizeMode.NoResize, true);
        SetResourceReference(FontFamilyProperty, "TextFont");
        SetResourceReference(FontSizeProperty, "TextSize");
        SetResourceReference(ForegroundProperty, "Ink");
        card.SetResourceReference(Border.BackgroundProperty, "Surface");
        card.SetResourceReference(Border.BorderBrushProperty, "Line");
        note.SetResourceReference(StyleProperty, "NoteText");
        AutomationProperties.SetLiveSetting(text, AutomationLiveSetting.Polite);
        var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { text, note } };
        DockPanel.SetDock(sign, Dock.Left);
        card.Child = new DockPanel { Children = { sign, words } };
        Content = card;
        rest.Tick += (_, _) => Leave();
        card.MouseLeftButtonUp += (_, _) => { Leave(); Clicked?.Invoke(); };
    }

    /// <summary>A click on the card: usually the main window.</summary>
    public event Action? Clicked;

    /// <summary>The flower of the program.</summary>
    public object? Sign { get => sign.Content; set => sign.Content = value; }

    /// <param name="icon">TrayIcon.Bounds(); null puts it at the pointer.</param>
    /// <param name="longer">There is much to read, for example after the first start.</param>
    public async void Say(string words, string? more, System.Drawing.Rectangle? icon, bool longer = false)
    {
        rest.Stop();
        rest.Interval = TimeSpan.FromSeconds(Timings.Get(longer ? "hint-long" : "hint").Seconds);
        var shown = IsVisible && !leaving;
        leaving = false;
        text.Say(words);
        note.Text = more ?? "";
        note.Visibility = more == null ? Visibility.Collapsed : Visibility.Visible;
        if (!shown)
        {
            card.Opacity = Animations.Allowed && !IsVisible ? 0 : card.Opacity;
            Screens.NoActivate(this, true);
            Show();
        }
        slide = Screens.PlaceBeside(this, icon ?? Screens.Cursor());
        if (!shown && Animations.Allowed) await Animations.Slide(card, slide, default, 1, "tray-open");
        else card.Opacity = 1;
        if (IsVisible && !leaving) rest.Start();
    }

    /// <summary>The menu has opened or the card was clicked.</summary>
    public async void Leave()
    {
        rest.Stop();
        if (!IsVisible || leaving) return;
        leaving = true;
        if (Animations.Allowed) await Animations.Slide(card, default, slide, 0, "tray-close");
        if (!leaving) return; // New words have come meanwhile.
        leaving = false;
        Hide();
    }
}
