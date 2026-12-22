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
    private bool moving, hovered;
    private RayStroke[] rest = [];

    public static readonly DependencyProperty MenuIconProperty = DependencyProperty.Register(nameof(MenuIcon), typeof(MenuIcon),
        typeof(MenuIconView), new PropertyMetadata(MenuIcon.Settings, (d, _) => { var view = (MenuIconView)d; view.Reset(); view.Refresh(); }));
    public MenuIcon MenuIcon { get => (MenuIcon)GetValue(MenuIconProperty); set => SetValue(MenuIconProperty, value); }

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
        motion = Flower is { } flower ? new MenuHoverMotion(flower, MenuIcon, Policy) : null;
        frame = rest = Flower is { } own ? MenuIconMorph.Frame(own, MenuIcon, 0) : MenuIconShape.Strokes(MenuIcon);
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
        Painter.Draw(dc, new Rect(RenderSize), frame, Palette, moving && !frame.SequenceEqual(rest) ? null : ColorOf(InkBrush));
    }
}
