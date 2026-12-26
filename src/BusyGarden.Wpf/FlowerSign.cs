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
    private HeaderBloomMotion? bloom;
    private RayStroke[] frame = [];
    private readonly RayPainter pale = new(); // Its colors differ: one painter would make its pens anew in every frame.
    private LanternScene? update;
    private int? icon;
    private int size;
    private bool explicitShape, hovered;

    public static readonly DependencyProperty BloomOnHoverProperty = DependencyProperty.Register(nameof(BloomOnHover), typeof(bool),
        typeof(FlowerSign), new PropertyMetadata(false, (d, _) => ((FlowerSign)d).Refresh()));
    public bool BloomOnHover { get => (bool)GetValue(BloomOnHoverProperty); set => SetValue(BloomOnHoverProperty, value); }

    /// <summary>What the flower shows. FlowerUpdate, a download, is for every flower; LanternState and EyeState, the work of the program, only for a lantern and an eye. Without it the lantern is lit and the eye open.</summary>
    public IFlowerStage? Stage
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
    private IFlowerStage? stage;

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
        Live?.Rest();
        frame = Flower is not { } flower ? [] :
            icon is int n ? RaySignShape.Icon(flower, n, Count) :
            !explicitShape && size < 30 ? RaySignShape.Icon(flower, size, Count) : RaySignShape.Of(flower, Count);
    }

    protected override void UpdateFrame(double now)
    {
        if (Flower is not { } flower) return;
        if (Live is { } live)
        {
            live.Update(stage, size < 30 ? null : IsVisible && BloomOnHover && hovered, Policy, now);
            return;
        }
        update = (stage as FlowerUpdate)?.At(now);
        if (update is { Loading: not null }) return;
        if (update is { Pose: { Strength: > 0 } looks })
        {
            var life = FlowerLife.Of(flower).InIcon(flower, Count, looks.Seconds);
            frame = [.. RaySignShape.Of(flower, Count).Select((ray, i) => RaySignShape.Blend(ray, life[i], looks.Strength))];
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

    protected override bool Moving(double now) => morph?.Moving(now) == true || bloom?.Moving(now) == true || (Live is { } live ? live.Moving(stage, now) : (stage as FlowerUpdate)?.Moving(now) == true);
    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
        if (Live is { } live)
        {
            live.Sign(dc, new Rect(RenderSize), Look);
            return;
        }
        var side = Math.Min(ActualWidth, ActualHeight);
        var pad = frame.Any(r => r.Part == RayPart.Stem) ? side * .12 : 0;
        var box = new Rect(RenderSize);
        if (update?.Loading is { } file && Flower is { } flower)
        {
            if (FlowerLife.Of(flower).Loading(flower, Count, file) is { } own)
            {
                box.Inflate(-pad, -pad);
                Painter.Draw(dc, box, own, Palette);
                return;
            }
            // The ring of the icon goes a little out of its box.
            pad = RaySignShape.Mix(side * .1, pad, 1 - file.Load);
            box.Inflate(-pad, -pad);
            var bold = UpdatePainter.Bold(file.Load);
            RayStroke[] rays = [.. MenuIconMorph.Frame(flower, Icons.Get("update"), 1 - file.Load, Count).Select(ray => ray with { Width = ray.Width * bold })];
            UpdatePainter.Arrow(dc, box, file, (side / 2 - pad) / Icons.Radius, Look, look => (look == Look ? Painter : pale).Draw(dc, box, rays, (look.First, look.Second, look.Hero)));
            return;
        }
        if (update is { } scene) box.Offset(scene.Pose.X * side / 2, 0);
        box.Inflate(-pad, -pad);
        Painter.Draw(dc, box, frame, Palette, finest: Diameter < 48 ? RayPainter.Finest(Count + 1) : 1);
    }
}
