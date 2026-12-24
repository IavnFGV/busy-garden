using System.Windows;
using System.Windows.Media;
using BusyGarden.Motion;
using BusyGarden.Motion.Data;
using BusyGarden.Wpf;
using Colors = BusyGarden.Motion.Data.Colors;

namespace BusyGarden.Gallery;

/// <summary>Frames of everything an eye does, side by side: the board of chats, the header, small sizes, one color, every icon.</summary>
internal sealed class EyeSheet(Flower flower) : FrameworkElement
{
    private const double Cell = 110;
    private const int Across = 10;
    private static readonly int[] Small = [16, 20, 24, 32, 34, 48];
    private static int Rows => 6 + (Icons.All.Count() + 1) / 2;

    internal EyeSheet Paint()
    {
        Resources = Theme.Colors(Colors.Current.Pair(flower.Pair ?? flower.Id), Theme.Current!.Dark, flower);
        return this;
    }

    protected override Size MeasureOverride(Size available) => new(Cell * Across, Cell * Rows);

    protected override void OnRender(DrawingContext canvas)
    {
        canvas.DrawRectangle(SceneLayer.BrushFor("Surface", this), null, new Rect(RenderSize));
        var eye = Eye.Of(flower)!;
        var (first, second, hero) = SceneLayer.PaletteOf(this);
        var colors = new EyePainter.Colors(first, second, hero, SceneLayer.ColorFor("Ink", this), Theme.Color(flower.Eye!.Ink));
        var policy = new RayMotion();
        void Row(int row, Func<int, EyePose> pose)
        {
            for (var i = 0; i < Across; i++)
            {
                var box = new Rect(i * Cell + 5, row * Cell + 5, Cell - 10, Cell - 10);
                EyePainter.Draw(canvas, box, eye.Draw(pose(i), box.Width), colors);
            }
        }

        // One chat waits on the right, one more on the left; both are answered.
        var state = new EyeState(flower, policy, id => id == "right" ? (1, 0) : (-1, .3));
        double Part(int i, string timing) => i / (Across - 1.0) * Timings.Get(timing).Seconds;
        state.Waits("right", 0);
        Row(0, i => state.At(Part(i, "hover")));
        state.Waits("left", 10);
        Row(1, i => state.At(10 + Part(i, "shake")));
        state.Answered("right", 20);
        state.At(30);
        state.Answered("left", 30);
        Row(2, i => state.At(30 + Part(i, "settle")));
        foreach (var turn in new[] { 0, 1 }) Row(3 + turn, i => EyebrightLife.Turn(flower, turn, i / (Across - 1.0)));

        var x = 12.0;
        foreach (var size in Small)
            foreach (var pose in new[] { EyePose.Calm, eye.Drowsy })
            {
                EyePainter.Draw(canvas, new Rect(x, 5 * Cell + 30, size, size), eye.Draw(pose, size), colors);
                x += size + 14;
            }
        // One color for everything: high contrast, a filled button.
        var plain = new EyePainter.Colors(colors.Ink, colors.Ink, colors.Ink, colors.Ink, colors.Pupil);
        foreach (var picture in new[] { eye.Draw(EyePose.Calm, 60), eye.Draw(eye.Drowsy, 60), eye.Icon(Icons.Get("settings"), 0, EyePose.Calm, 60), eye.Icon(Icons.Get("update"), .6, EyePose.Calm, 60) })
        {
            EyePainter.Draw(canvas, new Rect(x, 5 * Cell + 20, 60, 60), picture, plain);
            x += 72;
        }
        foreach (var (icon, k) in Icons.All.Select((icon, k) => (icon, k)))
            for (var i = 0; i < 5; i++)
            {
                var ink = icon.Color is { } own ? SceneLayer.ColorFor(own.ToString()!, this) : colors.Ink;
                EyePainter.Draw(canvas, new Rect((i + k % 2 * 5) * Cell + 15, (6 + k / 2) * Cell + 15, 80, 80), eye.Icon(icon, i / 4.0, EyePose.Calm, 80), colors with { Ink = ink });
            }
    }
}
