using System.Windows;
using System.Windows.Media;
using BusyGarden.Motion;
using BusyGarden.Motion.Data;

namespace BusyGarden.Wpf;

/// <summary>A flower that is not made of rays, as one view shows it: a lantern or an eye. The views ask it the same things and do not know which one it is.</summary>
internal abstract class LiveSign(Flower flower)
{
    internal readonly record struct Look(Color First, Color Second, Color Hero, Color Ink)
    {
        internal static Look Of((Color First, Color Second, Color Hero) sign, Color ink) => new(sign.First, sign.Second, sign.Hero, ink);
    }

    /// <summary>An icon that becomes the flower under the mouse.</summary>
    internal abstract class Icon
    {
        public abstract void Hover(bool value, double now);
        public abstract bool Moving(double now);
        public abstract void Draw(DrawingContext canvas, Rect box, Look look, double now);

        protected static void Turned(DrawingContext canvas, Point middle, double degrees, Action draw)
        {
            if (degrees != 0) canvas.PushTransform(new RotateTransform(degrees, middle.X, middle.Y));
            draw();
            if (degrees != 0) canvas.Pop();
        }
    }

    /// <summary>Null for a flower of rays: RayPainter draws it.</summary>
    internal static LiveSign? Of(Flower? flower) =>
        Lantern.Of(flower) is { } lantern ? new LanternSign(flower!, lantern) : Eye.Of(flower) is { } eye ? new EyeSign(flower!, eye) : null;

    /// <summary>For the clock: what the stage shows, in the colors of the taskbar.</summary>
    internal static DrawIcon Tray(Flower flower, IFlowerStage stage) => stage switch
    {
        ILanternStage lantern => LanternPainter.Icon(flower, () => lantern.At(Animations.Now).Pose),
        IEyeStage eye => EyePainter.Icon(flower, () => eye.At(Animations.Now)),
        _ => throw new ArgumentException("A stage of an unknown flower.", nameof(stage)),
    };

    internal Flower Flower => flower;

    /// <summary>Forgets the mouse.</summary>
    internal abstract void Rest();

    /// <summary>What the sign shows from now on.</summary>
    /// <param name="stage">Of another flower it is not heard.</param>
    /// <param name="hovered">Null: too small to live under the mouse.</param>
    internal abstract void Update(IFlowerStage? stage, bool? hovered, RayMotion policy, double now);
    internal abstract bool Moving(IFlowerStage? stage, double now);
    internal abstract void Sign(DrawingContext canvas, Rect box, Look look);

    /// <summary>Null when this icon has no way into the flower: rays draw it.</summary>
    internal abstract Icon? IconOf(RayIcon icon, RayMotion policy);

    /// <param name="open">0 is the icon, 1 the flower.</param>
    /// <returns>False when rays have to draw it.</returns>
    internal abstract bool Unfold(DrawingContext canvas, Rect box, RayIcon icon, double open, Look look);

    /// <summary>Whether it can fly from this icon to this one; null is the flower itself.</summary>
    internal abstract bool Flies(RayIcon? icon, RayIcon? landing);

    /// <summary>In the first half of the way the icon opens into the flower, in the second the flower takes the size it has in the header, or the icon it stands there as.</summary>
    /// <param name="size">In the header, in units of the window.</param>
    /// <param name="own">The color of the icon it is now. The lantern flies in the color of the text.</param>
    internal abstract void Fly(DrawingContext canvas, Rect box, RayIcon? icon, RayIcon? landing, double t, double size, Look look, Color own);

    private static Point Middle(Rect box) => new(box.X + box.Width / 2, box.Y + box.Height / 2);
    private static double Side(Rect box) => Math.Min(box.Width, box.Height);

    private sealed class LanternSign(Flower flower, Lantern lantern) : LiveSign(flower)
    {
        private readonly LanternPainter painter = new();
        private LanternHover? visit;
        private LanternScene scene = new(LanternPose.Lit);

        private LanternPainter.Colors Colors(Look look) => new(look.First, look.Second, look.Hero, look.Ink, Flower.Lantern!);

        internal override void Rest() => visit = null;

        internal override void Update(IFlowerStage? stage, bool? hovered, RayMotion policy, double now)
        {
            scene = (stage as ILanternStage)?.At(now) ?? new(LanternPose.Lit);
            if (hovered is not { } on) return;
            visit ??= new(policy);
            visit.Hover(on, now);
            if (scene.Loading == null) scene = scene with { Pose = visit.At(scene.Pose, now) };
        }

        internal override bool Moving(IFlowerStage? stage, double now) => visit?.Moving(now) == true || (stage as ILanternStage)?.Moving(now) == true;
        internal override void Sign(DrawingContext canvas, Rect box, Look look) => painter.Sign(canvas, box, lantern, scene, Colors(look));
        internal override Icon? IconOf(RayIcon icon, RayMotion policy) => lantern.Knows(icon) ? new Live(this, new(lantern, icon, policy)) : null;

        internal override bool Unfold(DrawingContext canvas, Rect box, RayIcon icon, double open, Look look)
        {
            if (!lantern.Knows(icon)) return false;
            painter.Draw(canvas, Middle(box), Side(box) / 2, lantern.Icon(icon, open, LanternPose.Lit, Side(box)), Colors(look), 1, 1 - open);
            return true;
        }

        internal override bool Flies(RayIcon? icon, RayIcon? landing) => landing == null && (icon == null || lantern.Knows(icon));

        internal override void Fly(DrawingContext canvas, Rect box, RayIcon? icon, RayIcon? landing, double t, double size, Look look, Color own)
        {
            var pose = scene.Loading == null ? scene.Pose : LanternPose.Lit;
            if (icon == null) painter.Sign(canvas, box, lantern, new(pose), Colors(look));
            else if (t < .5) painter.Draw(canvas, Middle(box), box.Width / 2, lantern.Icon(icon, FlightMotion.MenuMorph(t), pose, size), Colors(look), 1 - (1 - pose.Light) * t * 2, 1 - FlightMotion.MenuMorph(t));
            else painter.Land(canvas, box, lantern, pose, Colors(look), RaySignShape.Smooth(t * 2 - 1), size);
        }

        private sealed class Live(LanternSign sign, LanternIcon icon) : Icon
        {
            public override void Hover(bool value, double now) => icon.Hover(value, now);
            public override bool Moving(double now) => icon.Moving(now);

            public override void Draw(DrawingContext canvas, Rect box, Look look, double now)
            {
                var (picture, share, turn) = icon.At(now, Side(box));
                Turned(canvas, Middle(box), turn * 180 / Math.PI, () => sign.painter.Draw(canvas, Middle(box), Side(box) / 2, picture, sign.Colors(look), 1, 1 - share));
            }
        }
    }

    private sealed class EyeSign(Flower flower, Eye eye) : LiveSign(flower)
    {
        private EyeHover? visit;
        private double aside;
        private const double Apart = .44; // The eye is nearer to the middle than this, in units of the flower.
        private EyePose pose = EyePose.Calm;
        private LanternLoading? loading;

        private void Paint(DrawingContext canvas, Rect box, EyePicture picture, Look look)
        {
            EyePainter.Draw(canvas, box, picture, new(look.First, look.Second, look.Hero, look.Ink, Theme.Color(Flower.Eye!.Ink)));
        }

        internal override void Rest() => visit = null;

        internal override void Update(IFlowerStage? stage, bool? hovered, RayMotion policy, double now)
        {
            pose = (stage as IEyeStage)?.At(now) ?? EyePose.Calm;
            (loading, aside) = (null, 0);
            if (stage is FlowerUpdate update)
            {
                var scene = update.At(now);
                loading = scene.Loading;
                pose = EyePose.Mix(pose, EyebrightLife.Glance(Flower, scene.Pose.Seconds / Timings.Get("lap").Seconds), scene.Pose.Strength);
                aside = scene.Pose.X;
            }
            if (hovered is not { } on) return;
            visit ??= new(Flower, policy);
            visit.Hover(on, pose, now);
            pose = visit.At(pose, now);
        }

        internal override bool Moving(IFlowerStage? stage, double now) => visit?.Moving(now) == true || stage is IEyeStage or FlowerUpdate && stage.Moving(now);

        internal override void Sign(DrawingContext canvas, Rect box, Look look)
        {
            box.Offset(aside * Side(box) / 2, 0);
            if (loading is not { } file)
            {
                Paint(canvas, box, eye.Draw(pose, Side(box)), look);
                return;
            }
            // Its petals keep their form: the drops fall into the eye, the edge is colored.
            var (falling, drop) = EyebrightLife.Drops(file);
            var picture = eye.Draw(falling, Side(box));
            var unit = Side(box) / 2 / picture.Reach;
            UpdatePainter.Around(canvas, box, file, Apart * unit, look, colors => Paint(canvas, box, picture, colors));
            if (drop is not { } falls) return;
            var (from, to) = (-picture.Reach * .9, picture.Gold.Spot.Y);
            EyePainter.Drop(canvas, Middle(box) + new Vector(0, from + (to - from) * falls.Fallen) * unit, .1 * falls.Size * unit, look);
        }

        internal override Icon IconOf(RayIcon icon, RayMotion policy) => new Live(this, new(Flower, icon, policy));

        internal override bool Unfold(DrawingContext canvas, Rect box, RayIcon icon, double open, Look look)
        {
            Paint(canvas, box, eye.Icon(icon, open, EyePose.Calm, Side(box)), look);
            return true;
        }

        internal override bool Flies(RayIcon? icon, RayIcon? landing) => true;

        internal override void Fly(DrawingContext canvas, Rect box, RayIcon? icon, RayIcon? landing, double t, double size, Look look, Color own) => Paint(canvas, box,
            t < .5 && icon != null ? eye.Icon(icon, FlightMotion.MenuMorph(t), pose, size) :
            t >= .5 && landing != null ? eye.Icon(landing, FlightMotion.MenuMorph(1 - t), pose, size) :
            icon != null || landing != null ? eye.Land(pose, RaySignShape.Smooth(landing != null ? 1 - t * 2 : t * 2 - 1), size) : eye.Draw(pose, size), look with { Ink = own });

        private sealed class Live(EyeSign sign, EyeIcon icon) : Icon
        {
            public override void Hover(bool value, double now) => icon.Hover(value, now);
            public override bool Moving(double now) => icon.Moving(now);

            public override void Draw(DrawingContext canvas, Rect box, Look look, double now)
            {
                var (picture, turn) = icon.At(now, Side(box));
                Turned(canvas, Middle(box), turn, () => sign.Paint(canvas, box, picture, look));
            }
        }
    }
}
