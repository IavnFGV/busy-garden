using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Palisadnik.Motion;
using Palisadnik.Motion.Data;
using Palisadnik.Wpf;

namespace Palisadnik.Gallery;

/// <summary>The sign of the family and both its names.</summary>
public sealed class BirdhousePage : ScrollViewer
{
    public BirdhousePage()
    {
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        Focusable = false;
        var panel = new StackPanel { Margin = new Thickness(0, 0, 8, 0) };
        Content = panel;
        panel.Children.Add(FlowerPage.Words(Speech.Of("Палисадник", "Pocket Garden"), "PageText"));

        FlowerPage.Add(panel, Speech.Of("Скворечник", "Birdhouse"), Speech.Of("Наведите мышь: жильцы оживут.", "Point at it: everybody at home comes to life."));
        panel.Children.Add(new BirdhouseSign { Width = 130, Height = 130, HorizontalAlignment = HorizontalAlignment.Left });

        FlowerPage.Add(panel, Speech.Of("Названия", "Names"), Speech.Of("Кнопка сворачивает название в домик и складывает обратно.", "The button turns the name into the house and back."));
        foreach (var (text, hero) in BirdhouseName.Names)
        {
            var name = new BirdhouseName(text, hero) { Width = 330, Height = 84, Margin = new Thickness(0, 4, 8, 4) };
            Button turn = null!;
            string Next() => name.Folded ? Speech.Of("Сложить название", "Make the name") : Speech.Of("Свернуть в домик", "Back to the house");
            turn = FlowerPage.Button(Next(), () =>
            {
                name.Turn();
                turn.Content = Next();
            });
            var line = new WrapPanel();
            line.Children.Add(name);
            line.Children.Add(turn);
            panel.Children.Add(line);
        }
    }
}

/// <summary>A name of the family that turns into the birdhouse. The beak of the bird is a bar in a letter.</summary>
internal sealed class BirdhouseName : RayView
{
    internal static readonly (string Text, (int, int) Hero)[] Names = [("Палисадник", (7, 2)), ("Pocket Garden", (4, 1))];

    private static readonly (RayStroke Ray, Birdhouse.Paint Paint)[] House = Birdhouse.Rays();
    private readonly RayWord word;
    private RayStroke[] name = [];
    private double progress = 1, last;

    public BirdhouseName(string text, (int, int) hero)
    {
        word = Letters.Current.Word(text, hero);
        AutomationProperties.SetName(this, text);
        SizeChanged += (_, _) => { Arrange(); Refresh(); };
    }

    public bool Folded { get; private set; }

    /// <summary>To the house or back, also from the middle of the way.</summary>
    public void Turn()
    {
        if (!Moving(Now)) last = Now;
        Folded = !Folded;
        Refresh();
    }

    // The house takes the whole height and a long name the whole width: the rays grow on the way.
    private void Arrange()
    {
        if (ActualWidth <= 0 || ActualHeight <= 0) return;
        var letters = Letters.Current;
        var tail = 2 * (letters.Below - letters.Base) / (letters.Base - letters.Cap + letters.Stroke);
        var size = Math.Min(2 / (2 + tail), ActualWidth * 2 / word.Length / ActualHeight);
        name = RayPairs.Order(House.Select(part => part.Ray).ToArray(), word.Rays(House.Length)
            .Select(ray => new RayStroke(ray) with { X = ray.X * size, Y = ray.Y * size, Half = ray.Half * size, Width = ray.Width * size, Bend = ray.Bend * size }).ToArray());
    }

    protected override void OnConnected() => last = Now;
    protected override void Reset() => progress = Folded ? 0 : 1;

    protected override void UpdateFrame(double now)
    {
        if (!Animations.Allowed) { Reset(); return; }
        var step = Math.Clamp(now - last, 0, .05) / Timings.Get("morph").Seconds;
        last = now;
        progress = Math.Clamp(progress + (Folded ? -step : step), 0, 1);
    }

    protected override bool Moving(double now) => Animations.Allowed && progress != (Folded ? 0 : 1);

    protected override void OnRender(DrawingContext canvas)
    {
        base.OnRender(canvas);
        if (name.Length == 0 || Theme.Current is not { } theme) return;
        var frame = progress <= 0 ? House.Select(part => part.Ray).ToArray() : SignMorph.Frame(House.Select(part => part.Ray).ToArray(), name, progress);
        var (first, second, _) = SceneLayer.PaletteOf(this);
        var reach = Math.Max(.7, frame.Max(ray => Math.Abs(ray.X)));
        var gradient = new LinearGradientBrush(first, second, new Point(-reach, 0), new Point(reach, 0)) { MappingMode = BrushMappingMode.Absolute };
        var brushes = Birdhouse.Brushes(gradient, theme.Dark, theme.Contrast);
        canvas.PushTransform(new TranslateTransform(ActualWidth / 2, ActualHeight / 2));
        canvas.PushTransform(new ScaleTransform(ActualHeight / 2, ActualHeight / 2));
        for (var i = 0; i < frame.Length; i++)
        {
            var ray = frame[i];
            var along = new Vector(Math.Cos(ray.Angle), Math.Sin(ray.Angle));
            var middle = new Point(ray.X, ray.Y);
            var line = new StreamGeometry();
            using (var path = line.Open())
            {
                path.BeginFigure(middle - along * ray.Half, false, false);
                path.QuadraticBezierTo(middle + new Vector(-along.Y, along.X) * (2 * ray.Bend), middle + along * ray.Half, true, false);
            }
            canvas.PushOpacity(ray.Opacity);
            Stroke(brushes[House[i].Paint]);
            // The guests take the color of the name on the way, only the hero keeps its own.
            if (!ray.Hero && House[i].Paint != Birdhouse.Paint.House && progress > 0)
            {
                canvas.PushOpacity(progress);
                Stroke(gradient);
                canvas.Pop();
            }
            canvas.Pop();

            void Stroke(Brush brush) => canvas.DrawGeometry(null, new Pen(brush, ray.Width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, line);
        }
        canvas.Pop();
        canvas.Pop();
    }
}
