using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using BusyGarden.Motion;
using BusyGarden.Motion.Data;

namespace BusyGarden.Wpf;

public sealed class MenuIconView : RayView
{
    private FrameworkElement? owner;
    private MenuHoverMotion? motion;
    private LanternIcon? lantern;
    private RayStroke[] frame = [];
    private static readonly DependencyProperty AccentBrush = DependencyProperty.Register(nameof(AccentBrush), typeof(Brush), typeof(MenuIconView),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
    private static readonly DependencyProperty OwnBrush = DependencyProperty.Register(nameof(OwnBrush), typeof(Brush), typeof(MenuIconView),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
    private bool moving, hovered, focused;

    public MenuIconView() => SetResourceReference(AccentBrush, "Accent");

    public static readonly DependencyProperty IconProperty = DependencyProperty.Register(nameof(Icon), typeof(string),
        typeof(MenuIconView), new PropertyMetadata(null, (d, _) => { var view = (MenuIconView)d; view.Reset(); view.Refresh(); }));

    /// <summary>The name from data/icons.json or from the icons of the program. A button needs only Sign.Icon.</summary>
    public string? Icon { get => (string?)GetValue(IconProperty); set => SetValue(IconProperty, value); }

    protected override void OnConnected()
    {
        for (DependencyObject? at = this; at != null; at = VisualTreeHelper.GetParent(at))
            if (at is ButtonBase or MenuItem or ListBoxItem) { owner = (FrameworkElement)at; break; }
        owner ??= this;
        hovered = owner.IsMouseOver;
        FocusChanged();
        owner.MouseEnter += Enter;
        owner.MouseLeave += Leave;
        owner.IsKeyboardFocusWithinChanged += FocusChanged;
        owner.AddHandler(ButtonBase.ClickEvent, (RoutedEventHandler)Pressed, true);
        owner.AddHandler(MenuItem.ClickEvent, (RoutedEventHandler)Pressed, true);
        owner.AddHandler(ListBoxItem.SelectedEvent, (RoutedEventHandler)Pressed, true);
        owner.IsEnabledChanged += StateChanged;
    }

    protected override void OnDisconnected()
    {
        if (owner == null) return;
        owner.MouseEnter -= Enter;
        owner.MouseLeave -= Leave;
        owner.IsKeyboardFocusWithinChanged -= FocusChanged;
        owner.RemoveHandler(ButtonBase.ClickEvent, (RoutedEventHandler)Pressed);
        owner.RemoveHandler(MenuItem.ClickEvent, (RoutedEventHandler)Pressed);
        owner.RemoveHandler(ListBoxItem.SelectedEvent, (RoutedEventHandler)Pressed);
        owner.IsEnabledChanged -= StateChanged;
        owner = null;
        hovered = focused = false;
    }

    private void Enter(object sender, MouseEventArgs e) { hovered = true; Refresh(); }
    private void Leave(object sender, MouseEventArgs e) { hovered = false; Refresh(); }

    private void FocusChanged(object sender, DependencyPropertyChangedEventArgs e) { FocusChanged(); Refresh(); }

    // After a click the focus stays on the button; only the one brought by a key brings the flower.
    private void FocusChanged() => focused = owner!.IsKeyboardFocusWithin && InputManager.Current.MostRecentInputDevice is KeyboardDevice;

    // It has done its work: back to the icon until the next visit.
    private void Pressed(object sender, RoutedEventArgs e) { hovered = focused = false; Refresh(); }

    private void StateChanged(object sender, DependencyPropertyChangedEventArgs e) => Refresh();

    protected override void Reset()
    {
        var icon = Icon is { } name ? Icons.Get(name) : null;
        lantern = icon != null && Lantern.Of(Flower) is { } light && light.Knows(icon) ? new LanternIcon(light, icon, Policy) : null;
        motion = lantern == null && icon != null && Flower is { } flower ? new MenuHoverMotion(flower, icon, Policy) : null;
        frame = icon == null ? [] : Flower is { } own ? MenuIconMorph.Still(own, icon) : MenuIconShape.Strokes(icon);
        if (icon?.Color is { } color) SetResourceReference(OwnBrush, color.ToString());
        else ClearValue(OwnBrush);
        moving = false;
    }

    protected override void UpdateFrame(double now)
    {
        var hover = owner is { IsEnabled: true } && (hovered || focused);
        if (lantern != null)
        {
            lantern.Hover(hover, now);
            moving = lantern.Moving(now);
            return;
        }
        if (motion == null) return;
        motion.Hover(hover, now);
        frame = motion.Frame(now);
        moving = motion.Moving(now);
    }

    protected override bool Moving(double now) => moving;
    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
        var ink = (owner as Control)?.Foreground is SolidColorBrush text ? text.Color : ColorOf(InkBrush);
        // On a filled button the flower would be lost in its own color.
        var filled = (owner as Control)?.Background is SolidColorBrush { Opacity: > 0 } back && back.Color == ColorOf(AccentBrush);
        if (!filled && GetValue(OwnBrush) is SolidColorBrush own) ink = own.Color;
        if (lantern != null)
        {
            var (picture, share, turn) = lantern.At(Now, Diameter);
            var middle = new Point(ActualWidth / 2, ActualHeight / 2);
            if (turn != 0) dc.PushTransform(new RotateTransform(turn * 180 / Math.PI, middle.X, middle.Y));
            Lanterns.Draw(dc, middle, Diameter / 2, picture, filled ? new(ink, ink, ink, ink, Flower!.Lantern!) : LanternColors with { Ink = ink }, 1, 1 - share);
            if (turn != 0) dc.Pop();
            return;
        }
        Painter.Draw(dc, new Rect(RenderSize), frame, filled ? (ink, ink, ink) : Palette, ink, thinnest: 1.5, finest: RayPainter.Finest(frame.Length));
    }
}
