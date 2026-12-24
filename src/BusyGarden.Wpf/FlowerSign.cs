using System.Windows;
using System.Windows.Media;
using BusyGarden.Motion;
using BusyGarden.Motion.Data;

namespace BusyGarden.Wpf;

public sealed class FlowerSign : RayView
{
    /// <summary>As small as an icon it is the same flower an icon turns into.</summary>
    protected override int Count => Flower is { } flower && Diameter < 48 ? flower.IconRays : base.Count;
    private RaySignMotion? morph;
    private LanternHover? visit;
    private LanternScene scene;
    private HeaderBloomMotion? bloom;
    private RayStroke[] frame = [];
    private int? icon;
    private int size;
    private bool explicitShape, hovered;

    public static readonly DependencyProperty BloomOnHoverProperty = DependencyProperty.Register(nameof(BloomOnHover), typeof(bool),
        typeof(FlowerSign), new PropertyMetadata(false, (d, _) => ((FlowerSign)d).Refresh()));
    public bool BloomOnHover { get => (bool)GetValue(BloomOnHoverProperty); set => SetValue(BloomOnHoverProperty, value); }

    /// <summary>What a lantern shows: the work of the program or a download. Without it the lantern is lit. The flowers of rays do not have it.</summary>
    public ILanternStage? Stage
    {
        get => stage;
        set
        {
            if (stage != null) stage.Changed -= StageChanged;
            stage = value;
            if (stage != null && IsLoaded) stage.Changed += StageChanged;
            Refresh();
        }
    }
    private ILanternStage? stage;

    // It lives longer than the window: a sign that is not shown must not be held by it.
    private void StageChanged()
    {
        if (Dispatcher.CheckAccess()) Refresh();
        else Dispatcher.InvokeAsync(Refresh);
    }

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
            // A petal that has left the flower does not go into the icon.
            morph.Set(frame[..(Count + 1)], now - Timings.Get("morph").Seconds);
        }
        if (next is int n) morph.SetIcon(n, now);
        else morph.SetFlower(now);
        bloom = null;
        Refresh();
    }

    protected override void OnConnected()
    {
        hovered = IsMouseOver;
        if (stage == null) return;
        stage.Changed -= StageChanged;
        stage.Changed += StageChanged;
    }

    protected override void OnDisconnected()
    {
        hovered = false;
        if (stage != null) stage.Changed -= StageChanged;
    }

    protected override void Reset()
    {
        morph = null;
        bloom = null;
        visit = null;
        frame = Flower is not { } flower ? [] :
            icon is int n ? RaySignShape.Icon(flower, n, Count) :
            !explicitShape && size < 30 ? RaySignShape.Icon(flower, size, Count) : RaySignShape.Of(flower, Count);
    }

    protected override void UpdateFrame(double now)
    {
        if (Flower is not { } flower) return;
        if (Lantern.Of(flower) != null)
        {
            scene = stage?.At(now) ?? new(LanternPose.Lit);
            if (size < 30) return;
            visit ??= new(Policy);
            visit.Hover(IsVisible && BloomOnHover && hovered, now);
            if (scene.Loading == null) scene = scene with { Pose = visit.At(scene.Pose, now) };
            return;
        }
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

    protected override bool Moving(double now) => morph?.Moving(now) == true || bloom?.Moving(now) == true || visit?.Moving(now) == true || Lantern.Of(Flower) != null && stage?.Moving(now) == true;
    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
        if (Lantern.Of(Flower) is { } lantern)
        {
            Lanterns.Sign(dc, new Rect(RenderSize), lantern, scene, LanternColors);
            return;
        }
        var pad = frame.Any(r => r.Part == RayPart.Stem) ? Math.Min(ActualWidth, ActualHeight) * .12 : 0;
        var box = new Rect(RenderSize);
        box.Inflate(-pad, -pad);
        Painter.Draw(dc, box, frame, Palette, finest: Diameter < 48 ? RayPainter.Finest(Count + 1) : 1);
    }
}
