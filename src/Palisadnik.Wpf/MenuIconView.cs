using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Palisadnik.Motion;
using Palisadnik.Motion.Data;

namespace Palisadnik.Wpf;

public sealed class MenuIconView : RayView
{
    private FrameworkElement? owner;
    private MenuHoverMotion? motion;
    private RayStroke[] frame = [];
    private static readonly DependencyProperty AccentBrush = DependencyProperty.Register(nameof(AccentBrush), typeof(Brush), typeof(MenuIconView),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
    private bool moving, hovered;

    public MenuIconView() => SetResourceReference(AccentBrush, "Accent");


    public static readonly DependencyProperty IconProperty = DependencyProperty.Register(nameof(Icon), typeof(string),
        typeof(MenuIconView), new PropertyMetadata(null, (d, _) => { var view = (MenuIconView)d; view.Reset(); view.Refresh(); }));

    /// <summary>The name from data/icons.json or from the icons of the program. A button needs only Sign.Icon.</summary>
    public string? Icon { get => (string?)GetValue(IconProperty); set => SetValue(IconProperty, value); }

    protected override void OnConnected()
    {
        for (DependencyObject? at = this; at != null; at = VisualTreeHelper.GetParent(at))
            if (at is ButtonBase or MenuItem) { owner = (FrameworkElement)at; break; }
        owner ??= this;
        hovered = owner.IsMouseOver;
        owner.MouseEnter += Enter;
        owner.MouseLeave += Leave;
        owner.IsKeyboardFocusWithinChanged += StateChanged;
        owner.IsEnabledChanged += StateChanged;
    }

    protected override void OnDisconnected()
    {
        if (owner == null) return;
        owner.MouseEnter -= Enter;
        owner.MouseLeave -= Leave;
        owner.IsKeyboardFocusWithinChanged -= StateChanged;
        owner.IsEnabledChanged -= StateChanged;
        owner = null;
        hovered = false;
    }

    private void Enter(object sender, System.Windows.Input.MouseEventArgs e) { hovered = true; Refresh(); }
    private void Leave(object sender, System.Windows.Input.MouseEventArgs e) { hovered = false; Refresh(); }

    private void StateChanged(object sender, DependencyPropertyChangedEventArgs e) => Refresh();

    protected override void Reset()
    {
        var icon = Icon is { } name ? Icons.Get(name) : null;
        motion = icon != null && Flower is { } flower ? new MenuHoverMotion(flower, icon, Policy) : null;
        frame = icon == null ? [] : Flower is { } own ? MenuIconMorph.Frame(own, icon, 0) : MenuIconShape.Strokes(icon);
        moving = false;
    }

    protected override void UpdateFrame(double now)
    {
        if (motion == null) return;
        motion.Hover(owner is { IsEnabled: true } && (hovered || owner.IsKeyboardFocusWithin), now);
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
        Painter.Draw(dc, new Rect(RenderSize), frame, filled ? (ink, ink, ink) : Palette, ink, thinnest: 1.5);
    }
}
