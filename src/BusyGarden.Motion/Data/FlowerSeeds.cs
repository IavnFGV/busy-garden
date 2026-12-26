using System.Runtime.CompilerServices;

namespace BusyGarden.Motion.Data;

/// <summary>The bigger the flower, the more petals, rays in a petal and seeds. Back: one more ray between two petals, of the petal behind.</summary>
public sealed record SeedStep
{
    public required int UpTo { get; init; }
    public required int Rays { get; init; }
    public required int Petals { get; init; }
    public required int Lines { get; init; }
    public required bool Back { get; init; }
    public required int Seeds { get; init; }
    public required double Width { get; init; }
}

/// <summary>
/// A sunflower: seeds lie by the golden angle, petals around them are separate rays that never close into an outline.
/// All the seeds are one ray for everything that moves, the hero, and each of them is its blade.
/// Everything but the center and the radius is told in radiuses of the head.
/// </summary>
public sealed record FlowerSeeds
{
    /// <summary>The golden angle: with it the spiral has no gaps.</summary>
    public static readonly double Golden = Math.PI * (3 - Math.Sqrt(5));

    public required double[] Center { get; init; }
    public required double Radius { get; init; }

    /// <summary>From where to where a petal goes.</summary>
    public required double From { get; init; }
    public required double To { get; init; }

    /// <summary>How much of its place a petal takes at its widest.</summary>
    public required double Spread { get; init; }
    public required double[] Behind { get; init; }

    /// <summary>The radius of the seeds; how long and how thick a seed is for the place it has.</summary>
    public required double Disk { get; init; }
    public required double Long { get; init; }
    public required double Thick { get; init; }
    public required SeedStep[] Steps { get; init; }

    internal void Check(Flower flower, Action<bool, string> need)
    {
        need(Center.Length == 2 && Radius > 0 && From > 0 && To > From && Disk > 0 && Disk < From && Spread is > 0 and <= 1 && Long > 0 && Thick > 0 && Behind.Length == 2 && Behind[1] > Behind[0],
            "seeds: center [x, y], radius больше нуля, to больше from, disk меньше from, spread от 0 до 1, behind [от, до]");
        var more = RayLines.Fewest(flower.Lines ?? []);
        need(Steps.Length > 0 && Steps.All(step => step.Petals > 1 && step.Lines > 1 && step.Seeds > 1 && step.Width > 0 && step.Rays >= step.Petals * (step.Lines + (step.Back ? 1 : 0)) + more)
            && Steps.Zip(Steps.Skip(1)).All(pair => pair.First.UpTo < pair.Second.UpTo && pair.First.Rays < pair.Second.Rays),
            "seeds: в steps хотя бы две линии, rays хватает на все линии, upTo и rays растут");
    }
}

/// <summary>The rays of one sunflower, cut once.</summary>
internal static class SeedDrawing
{
    private static readonly ConditionalWeakTable<FlowerSeeds, Dictionary<int, DataRay[]>> Known = new();

    /// <summary>The petals and the stem clockwise as in every flower, and all the seeds after them.</summary>
    public static DataRay[] Of(Flower flower, int count)
    {
        var head = flower.Seeds!;
        var known = Known.GetOrCreateValue(head);
        lock (known)
        {
            if (known.TryGetValue(count, out var rays)) return [.. rays];
            var step = head.Steps.LastOrDefault(step => step.Rays <= count) ?? head.Steps[0];
            var (x, y, r) = ((head.Center[0] - flower.Box!.Center[0]) / flower.Box.Radius, (head.Center[1] - flower.Box.Center[1]) / flower.Box.Radius, head.Radius / flower.Box.Radius);
            var lines = Petals(head, step).Select(line => new FanDrawing.Line(t => line.At(t) is var spot ? new(x + spot.X * r, y + spot.Y * r, spot.Width * r) : default))
                .Concat(RayLines.Whole(flower.Lines ?? [], flower.Box, flower.Width!.Value).Select(FanDrawing.Plain)).ToArray();
            known[count] = rays = [.. FanDrawing.Cut(lines, count), Hero(head, step.Seeds, x, y, r)];
            return [.. rays];
        }
    }

    private static IEnumerable<FanDrawing.Line> Petals(FlowerSeeds head, SeedStep step)
    {
        var wide = head.Spread * Math.PI / step.Petals;
        if (step.Back)
            for (var i = 0; i < step.Petals; i++) yield return Between(((i + .5) * Math.Tau / step.Petals, head.Behind[0]), null, ((i + .5) * Math.Tau / step.Petals, head.Behind[1]), step.Width);
        for (var i = 0; i < step.Petals; i++)
            for (var k = 0; k < step.Lines; k++)
            {
                var side = 2.0 * k / (step.Lines - 1) - 1;
                var (a, far) = (i * Math.Tau / step.Petals, Math.Pow(Math.Abs(side), 1.5)); // The outer rays are shorter: the tip stays open.
                yield return Between((a + side * wide * .66, head.From + .04 * far), (a + side * wide * 1.25, (head.From + head.To) / 2), (a + side * wide * .62, head.To - .2 * far), step.Width);
            }
    }

    private static FanDrawing.Line Between((double A, double R) from, (double A, double R)? pull, (double A, double R) to, double width)
    {
        static (double X, double Y) At((double A, double R) p) => (Math.Sin(p.A) * p.R, -Math.Cos(p.A) * p.R);
        var (a, b) = (At(from), At(to));
        var m = pull is { } p ? At(p) : ((a.X + b.X) / 2, (a.Y + b.Y) / 2);
        return new(t => new((1 - t) * (1 - t) * a.X + 2 * t * (1 - t) * m.Item1 + t * t * b.X, (1 - t) * (1 - t) * a.Y + 2 * t * (1 - t) * m.Item2 + t * t * b.Y, width));
    }

    // A blade is told in half lengths of the hero, so the seeds go and grow with it.
    private static DataRay Hero(FlowerSeeds head, int count, double x, double y, double r)
    {
        var step = 1 / Math.Sqrt(count);
        var blades = Enumerable.Range(0, count).Select(k =>
        {
            var (far, a) = (Math.Sqrt((k + .5) / count), k * FlowerSeeds.Golden);
            var lies = a - Math.PI / 2;
            return new DataRay(Math.Sin(a) * far, -Math.Cos(a) * far, lies - Math.PI * Math.Round(lies / Math.PI), head.Long * step, head.Thick * step, 0, RayPart.Petal, false);
        }).ToArray();
        return new(x, y, 0, head.Disk * r, head.Thick * step * head.Disk * r, 0, RayPart.Stem, true, Fan: 1, Blades: blades);
    }
}
