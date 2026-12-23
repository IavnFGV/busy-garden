using System.Windows;
using System.Windows.Media;
using BusyGarden.Motion;
using BusyGarden.Motion.Data;
using BusyGarden.Wpf;
using Colors = BusyGarden.Motion.Data.Colors;

namespace BusyGarden.Gallery;

/// <summary>Frames of everything a lantern does, side by side: the state of a program, the header, a download, small sizes, every icon.</summary>
internal sealed class LanternSheet(Flower flower) : FrameworkElement
{
    private const double Cell = 110;
    private const int Across = 10;
    private static readonly int[] Small = [16, 20, 24, 32, 34, 48];

    internal LanternSheet Paint()
    {
        Resources = Theme.Colors(Colors.Current.Pair(flower.Pair ?? flower.Id), Theme.Current!.Dark, flower);
        return this;
    }

    protected override Size MeasureOverride(Size available) => new(Cell * Across, Cell * 9);

    protected override void OnRender(DrawingContext canvas)
    {
        canvas.DrawRectangle(SceneLayer.BrushFor("Surface", this), null, new Rect(RenderSize));
        var (painter, lantern) = (new LanternPainter(), Lantern.Of(flower)!);
        var (first, second, hero) = SceneLayer.PaletteOf(this);
        var colors = new LanternPainter.Colors(first, second, hero, SceneLayer.ColorFor("Ink", this), flower.Lantern!);
        var policy = new RayMotion();
        Rect At(int row, int column) => new(column * Cell, row * Cell, Cell, Cell);
        void Row(int row, Func<int, LanternScene> scene) { for (var i = 0; i < Across; i++) painter.Sign(canvas, At(row, i), lantern, scene(i), colors); }

        var state = new LanternState(true, policy);
        state.Work(false, 0);
        Row(0, i => state.At(.2 + i * .235));
        state.Work(true, 10);
        Row(1, i => state.At(10 + i * .24));
        var header = new LanternHeader(new LanternState(true, policy), policy);
        header.PageChosen(0);
        var hover = new LanternHover(policy);
        hover.Hover(true, 0);
        Row(2, i => i < 4 ? header.At(i * Timings.Get("hover").Seconds / 4) : new(hover.At(LanternPose.Lit, Timings.Get("header-life").Seconds * ((i - 4) / 2 + .3 + i % 2 * .3))));
        foreach (var row in new[] { 3, 4 })
        {
            var update = new LanternUpdate(policy);
            update.Check(0);
            update.Answer(true, 1);
            update.Download(2);
            if (row == 4) { update.Cancelled(2.1); update.Download(4); }
            Row(row, i =>
            {
                var now = (row == 4 ? 4 : 2) + i * .28;
                update.Share(i / 9.0, now);
                if (i == 9) update.Done(now);
                return update.At(now + (i == 9 ? .3 : 0));
            });
        }
        var x = 12.0;
        foreach (var size in Small)
            foreach (var pose in new[] { LanternPose.Lit, LanternPose.Out })
            {
                painter.Sign(canvas, new Rect(x, 5 * Cell + 30, size, size), lantern, new(pose), colors);
                x += size + 14;
            }
        var known = Icons.All.Where(lantern.Knows).ToArray();
        for (var k = 0; k < known.Length; k++)
            for (var i = 0; i < 5; i++)
            {
                var box = At(6 + k / 2, i + k % 2 * 5);
                painter.Draw(canvas, new Point(box.X + Cell / 2, box.Y + Cell / 2), 40, lantern.Icon(known[k], i / 4.0, LanternPose.Lit, 96), colors, 1, 1 - i / 4.0);
            }
    }
}
