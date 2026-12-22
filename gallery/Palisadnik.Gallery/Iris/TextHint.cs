using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Palisadnik.Motion;
using Palisadnik.Motion.Data;
using Palisadnik.Wpf;

namespace Palisadnik.Gallery.Iris;

/// <summary>A draft for the iris: a small hint beside a corrected word. Its place is in the program, the library knows nothing of it.</summary>
public static class TextHint
{
    private static Hint? current;
    private static double Travel => Timings.Get("flight").Seconds * 2 + Timings.Get("hero-run").Seconds + Timings.Get("shake").Seconds;
    private static double Hold => Timings.Get("hover-rest").Seconds;
    private static double Fade => Timings.Get("lap-fade").Seconds;

    public static void Show(System.Drawing.Rectangle word, string oldWord, string newWord) =>
        Show(new Rect(word.X, word.Y, word.Width, word.Height), oldWord, newWord);

    public static void Show(Rect word, string oldWord, string newWord)
    {
        if (word.IsEmpty || Theme.Current?.Flower is not { } flower) return;
        try
        {
            current ??= new Hint();
            current.Fix(word, oldWord, newWord, flower);
        }
        catch (Exception) { current?.Dispose(); }
    }

    public static FrameworkElement Preview(string oldWord, string newWord, double progress) => new Still(oldWord, newWord, progress);

    private static FormattedText Text(string word, double scale) => new(word, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
        new Typeface(Application.Current?.TryFindResource("TextFont") as FontFamily ?? SystemFonts.MessageFontFamily,
            FontStyles.Normal, FontWeights.Normal, FontStretches.Normal),
        (Application.Current?.TryFindResource("TextSize") is double size ? size : SystemFonts.MessageFontSize) * scale,
        SceneLayer.BrushFor("Ink"), 1);

    private sealed class Card(string oldWord, string newWord, Flower flower, double scale)
    {
        private readonly FormattedText before = Text(oldWord, scale), after = Text(newWord, scale);
        private readonly RayPainter painter = new();
        private readonly RayStroke[] rays = RaySignShape.Of(flower, 48);
        internal Size Size => new(Math.Max(before.WidthIncludingTrailingWhitespace, after.WidthIncludingTrailingWhitespace) + 52 * scale,
            Math.Max(34 * scale, Math.Max(before.Height, after.Height) + 12 * scale));
        internal HeroPoint Home(Rect box) => new(box.X + 20 * scale, box.Y + box.Height / 2);
        internal HeroPoint Start(Rect box) => new(box.X + 40 * scale, box.Y + box.Height / 2);
        internal HeroPoint End(Rect box) => new(box.Right - 12 * scale, box.Y + box.Height / 2);

        internal void Draw(DrawingContext canvas, Rect box, TextHeroFrame frame, double opacity)
        {
            canvas.PushOpacity(opacity);
            canvas.DrawRoundedRectangle(SceneLayer.BrushFor("Raised"), new Pen(SceneLayer.BrushFor("Line"), scale), box, 8 * scale, 8 * scale);
            var home = Home(box);
            var flowerBox = new Rect(home.X - 14 * scale, home.Y - 14 * scale, 28 * scale, 28 * scale);
            painter.Draw(canvas, flowerBox, rays.Where(r => !r.Hero).Select(r => r with { Opacity = .3 + .7 * frame.PetalOpenness }), SceneLayer.PaletteOf());
            var start = Start(box);
            var width = Math.Max(0, End(box).X - start.X);
            var split = width * frame.WordFraction;
            canvas.PushClip(new RectangleGeometry(new Rect(start.X + split, box.Y, width - split, box.Height)));
            canvas.DrawText(before, new Point(start.X, start.Y - before.Height / 2));
            canvas.Pop();
            canvas.PushClip(new RectangleGeometry(new Rect(start.X, box.Y, split, box.Height)));
            canvas.DrawText(after, new Point(start.X, start.Y - after.Height / 2));
            canvas.Pop();
            var hero = SceneLayer.BrushFor("Hero");
            var point = new Point(frame.Point.X, frame.Point.Y);
            if (frame.Cursor) canvas.DrawLine(new Pen(hero, 2 * scale), point - new Vector(0, 9 * scale), point + new Vector(0, 9 * scale));
            else if (frame.Hero.State == "дома") painter.Draw(canvas, flowerBox, rays.Where(r => r.Hero), SceneLayer.PaletteOf());
            else canvas.DrawEllipse(hero, null, point, 3 * scale, 3 * scale);
            canvas.Pop();
        }
    }

    private sealed class Hint : IDisposable
    {
        private readonly SceneLayer layer = new();
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private readonly TextHeroMotion motion = new(RayMotion.Current);
        private Card? card;
        private Rect box;
        private Vector correction;
        private double started;
        private bool disposed, running;

        internal void Fix(Rect word, string oldWord, string newWord, Flower flower)
        {
            var animated = Animations.Allowed;
            var previous = card != null && animated ? FrameAt(clock.Elapsed.TotalSeconds).Point : (HeroPoint?)null;
            var center = new Point(word.X + word.Width / 2, word.Y + word.Height / 2);
            if (SceneLayer.WorkArea(center) is not { } area) { Dispose(); return; }
            layer.Present(new Rect(center.X, center.Y, 1, 1)); // Only to learn the scale of this screen.
            var scale = VisualTreeHelper.GetDpi(layer).DpiScaleX;
            card = new Card(oldWord, newWord, flower, scale);
            box = Place(word, card.Size, area);
            started = clock.Elapsed.TotalSeconds;
            motion.Fix(card.Home(box), card.Start(box), card.End(box), started);
            var origin = motion.Frame(started).Point;
            correction = previous is { } point ? new Vector(point.X - origin.X, point.Y - origin.Y) : new Vector();
            var room = box;
            if (previous is { } old) room.Union(new Rect(old.X - 12 * scale, old.Y - 12 * scale, 24 * scale, 24 * scale));
            room.Inflate(2 * scale, 2 * scale);
            layer.Present(room);
            Tick(null, EventArgs.Empty);
            if (disposed || running) return;
            running = true;
            CompositionTarget.Rendering += Tick;
        }

        private void Tick(object? sender, EventArgs e)
        {
            try
            {
                if (card == null) return;
                var elapsed = clock.Elapsed.TotalSeconds - started;
                var duration = (Animations.Allowed ? Travel : 0) + Hold;
                if (elapsed >= duration + Fade) { Dispose(); return; }
                var frame = FrameAt(clock.Elapsed.TotalSeconds);
                var opacity = Animations.Allowed ? 1 - Math.Clamp((elapsed - duration) / Fade, 0, 1) : 1;
                var picture = card;
                var place = box;
                layer.Draw(canvas => picture.Draw(canvas, place, frame, opacity));
            }
            catch (Exception) { Dispose(); }
        }

        private TextHeroFrame FrameAt(double now)
        {
            var frame = motion.Frame(now);
            if (frame.Hero.State != "летит") return frame;
            // A new hint can start while the previous flower is already at home.
            var offset = correction * (1 - MotionEase.At("flight", frame.Hero.Progress));
            return frame with { Point = new HeroPoint(frame.Point.X + offset.X, frame.Point.Y + offset.Y) };
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            CompositionTarget.Rendering -= Tick;
            card = null;
            if (current == this) current = null;
            layer.Close();
        }
    }

    public static Rect Place(Rect word, Size size, Rect work)
    {
        var width = Math.Min(size.Width, work.Width);
        var height = Math.Min(size.Height, work.Height);
        var x = Math.Clamp(word.X, work.Left, work.Right - width);
        var y = word.Bottom + height <= work.Bottom ? word.Bottom : word.Top - height;
        return new Rect(x, Math.Clamp(y, work.Top, work.Bottom - height), width, height);
    }

    private sealed class Still(string oldWord, string newWord, double progress) : FrameworkElement
    {
        private Card? card;
        protected override Size MeasureOverride(Size availableSize)
        {
            if (Theme.Current?.Flower is not { } flower) return new Size();
            card = new Card(oldWord, newWord, flower, 1);
            return card.Size;
        }

        protected override void OnRender(DrawingContext drawingContext)
        {
            if (card == null) return;
            var box = new Rect(RenderSize);
            var motion = new TextHeroMotion(new RayMotion { User = true, System = true });
            motion.Fix(card.Home(box), card.Start(box), card.End(box), 0);
            card.Draw(drawingContext, box, motion.Frame(Travel * Math.Clamp(progress, 0, 1)), 1);
        }
    }
}
