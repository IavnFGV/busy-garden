using System.Globalization;
using System.Windows;
using System.Windows.Media;
using BusyGarden.Motion;
using BusyGarden.Motion.Data;
using BusyGarden.Wpf;
using Colors = BusyGarden.Motion.Data.Colors;

namespace BusyGarden.Gallery;

/// <summary>Moments of everything a flower of rays does in the header, a row for each turn, and icons at rest. Only for the pictures.</summary>
internal sealed class TurnSheet : FrameworkElement
{
    private const double Cell = 96;
    private const int Moments = 12;
    private readonly Flower flower;
    private readonly bool dark;

    internal TurnSheet(Flower flower, bool dark)
    {
        (this.flower, this.dark) = (flower, dark);
        (Width, Height) = (Cell * Moments, Cell * 1.3 * FlowerLife.Of(flower).SignTurns.Count + Cell);
    }

    protected override void OnRender(DrawingContext canvas)
    {
        var colors = Theme.Colors(Colors.Current.Pair(flower.Pair ?? (Colors.Current.Pairs.Any(pair => pair.Id == flower.Id) ? flower.Id : "sea")), dark, flower);
        Color Of(string name) => ((SolidColorBrush)colors[name]).Color;
        canvas.DrawRectangle((Brush)colors["Raised"], null, new Rect(RenderSize));
        var (life, painter) = (FlowerLife.Of(flower), new RayPainter());
        for (var row = 0; row < life.SignTurns.Count; row++)
            for (var i = 0; i < Moments; i++)
            {
                var seconds = Timings.Get(life.SignTiming(row)).Seconds * i / (Moments - 1);
                var box = new Rect(i * Cell, row * Cell * 1.3, Cell, Cell);
                canvas.DrawText(new FormattedText($"{seconds:0.0}", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 13, (Brush)colors["Muted"], 1), new Point(box.X + 4, box.Y));
                box.Inflate(-Cell * .2, -Cell * .2);
                painter.Draw(canvas, box, life.SignTurns[row](flower, flower.RaysFor(Cell), seconds), (Of("SignFirst"), Of("SignSecond"), Of("Hero")));
            }

        var icons = Icons.All.Where(icon => icon.Color == null).Take(Moments - 1).Append(Icons.Get("sample")).ToArray();
        for (var i = 0; i < icons.Length; i++)
        {
            var rays = MenuIconMorph.Still(flower, icons[i]);
            painter.Draw(canvas, new Rect(i * Cell + 24, Height - Cell + 24, 48, 48), rays, (Of("SignFirst"), Of("SignSecond"), Of("Hero")), Of(icons[i].Color?.ToString() ?? "Ink"), thinnest: 1.5, finest: RayPainter.Finest(rays.Length));
        }
    }
}
