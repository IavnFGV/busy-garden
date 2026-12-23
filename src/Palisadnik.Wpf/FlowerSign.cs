using System.Windows;
using System.Windows.Media;
using Palisadnik.Motion;
using Palisadnik.Motion.Data;

namespace Palisadnik.Wpf;

public sealed class FlowerSign : RayView
{
    /// <summary>As small as an icon it is the same flower an icon turns into.</summary>
    protected override int Count => Flower is { } flower && Diameter < 48 ? flower.IconRays : base.Count;
    private RaySignMotion? morph;
    private HeaderBloomMotion? bloom;
    private RayStroke[] frame = [];
    private int? icon;
    private int size;
    private bool explicitShape, hovered;

    public static readonly DependencyProperty BloomOnHoverProperty = DependencyProperty.Register(nameof(BloomOnHover), typeof(bool),
        typeof(FlowerSign), new PropertyMetadata(false, (d, _) => ((FlowerSign)d).Refresh()));
    public bool BloomOnHover { get => (bool)GetValue(BloomOnHoverProperty); set => SetValue(BloomOnHoverProperty, value); }

    public FlowerSign()
    {
        MouseEnter += (_, _) => { hovered = true; Refresh(); };
        MouseLeave += (_, _) => { hovered = false; Refresh(); };
        SizeChanged += (_, _) =>
        {
            var next = (int)Math.Min(ActualWidth, ActualHeight);
            if (next == size) return;
            size = next;
            Reset();
            Refresh();
        };
    }

    public void TransformToIcon(int iconSize) => Transform(iconSize);
    public void TransformToFlower() => Transform(null);

    private void Transform(int? next)
    {
        icon = next;
        explicitShape = true;
        if (Flower is not { } flower) return;
        var now = Now;
        morph = new RaySignMotion(flower, Count, Policy);
        if (frame.Length != 0)
        {
            morph.Set(frame, now - Timings.Get("morph").Seconds);
        }
        if (next is int n) morph.SetIcon(n, now);
        else morph.SetFlower(now);
        bloom = null;
        Refresh();
    }

    protected override void OnConnected() => hovered = IsMouseOver;
    protected override void OnDisconnected() => hovered = false;

    protected override void Reset()
    {
        morph = null;
        bloom = null;
        frame = Flower is not { } flower ? [] :
            icon is int n ? RaySignShape.Icon(flower, n, Count) :
            !explicitShape && size < 30 ? RaySignShape.Icon(flower, size, Count) : RaySignShape.Of(flower, Count);
    }

    protected override void UpdateFrame(double now)
    {
        if (Flower is not { } flower) return;
        if (morph != null)
        {
            frame = morph.Frame(now);
            if (morph.Moving(now)) return;
            morph = null;
        }
        if (icon != null || !explicitShape && size < 30) return;
        bloom ??= new HeaderBloomMotion(flower, Count, Policy);
        bloom.Hover(IsVisible && BloomOnHover && hovered, now);
        frame = bloom.Frame(now);
    }

    protected override bool Moving(double now) => morph?.Moving(now) == true || bloom?.Moving(now) == true;
    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
        var pad = frame.Any(r => r.Part == RayPart.Stem) ? Math.Min(ActualWidth, ActualHeight) * .12 : 0;
        var box = new Rect(RenderSize);
        box.Inflate(-pad, -pad);
        Painter.Draw(dc, box, frame, Palette, finest: Diameter < 48 ? RayPainter.Finest(frame.Length) : 1);
    }
}
