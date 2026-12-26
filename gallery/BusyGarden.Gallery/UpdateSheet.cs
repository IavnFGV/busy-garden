using System.Windows;
using System.Windows.Controls;
using BusyGarden.Motion;
using BusyGarden.Motion.Data;
using BusyGarden.Wpf;
using Colors = BusyGarden.Motion.Data.Colors;

namespace BusyGarden.Gallery;

/// <summary>A download shown by every flower, moment by moment: a row for each flower. Only for the pictures.</summary>
internal sealed class UpdateSheet : StackPanel
{
    internal UpdateSheet()
    {
        foreach (var flower in Flower.All)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Resources = Theme.Colors(Colors.Current.Pair(flower.Pair ?? (Colors.Current.Pairs.Any(pair => pair.Id == flower.Id) ? flower.Id : "sea")), Theme.Current!.Dark, flower) };
            RayView.SetFlower(row, flower);
            row.Background = (System.Windows.Media.Brush)row.Resources["Raised"];
            foreach (var moment in Moments()) row.Children.Add(new FlowerSign { Width = 96, Height = 96, Margin = new Thickness(8), Stage = moment });
            Children.Add(row);
        }
    }

    // Each stage has lived so long that it stands at its moment now.
    private static IEnumerable<FlowerUpdate> Moments()
    {
        var morph = Timings.Get("morph").Seconds;
        foreach (var (ago, share) in new[] { (.02, 0), (morph * .4, 0), (morph * .7, 0), (morph + .1, .05), (morph + .5, .25), (morph + .75, .4), (morph + .95, .55), (morph + 1.2, .7), (morph + 2.6, .9) })
        {
            var stage = Begun(ago, share);
            yield return stage;
        }
        foreach (var part in new[] { .5, 2 })
        {
            var stage = Begun(5, 1);
            stage.Done(Animations.Now - morph * part);
            yield return stage;
        }
    }

    private static FlowerUpdate Begun(double ago, double share)
    {
        var (stage, start) = (new FlowerUpdate(new RayMotion()), Animations.Now - ago);
        stage.Check(start - 20);
        stage.Answer(true, start - 10);
        stage.Download(start);
        stage.Share(share, start);
        for (var i = 0; i < 40; i++) stage.At(start + ago * i / 40);
        return stage;
    }
}
