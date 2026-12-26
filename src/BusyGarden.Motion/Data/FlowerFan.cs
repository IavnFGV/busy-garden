using System.Runtime.CompilerServices;

namespace BusyGarden.Motion.Data;

/// <summary>The bigger the flower, the more wedges in a petal. From and To are radiuses.</summary>
public sealed record FanStep
{
    public required int UpTo { get; init; }
    public required int Rays { get; init; }
    public required int Lines { get; init; }
    public required double From { get; init; }
    public required double To { get; init; }
}

/// <summary>
/// Equal petals around the middle, each a fan of wedges: thin at the middle of the flower, thick at the edge.
/// One petal is the hero. It is one ray for everything that moves, and its wedges are its Blades.
/// </summary>
public sealed record FlowerFan
{
    public required int Petals { get; init; }

    /// <summary>The number of the petal that is the hero: 0 is the top one, then clockwise.</summary>
    public required int Hero { get; init; }

    /// <summary>Half of the angle of a petal: near the middle, on the way (it only pulls, as the middle point of a line) and at the edge.</summary>
    public required double[] Spread { get; init; }

    /// <summary>The share of the petal covered by the wedges, the rest is air.</summary>
    public required double Ink { get; init; }

    /// <summary>How much shorter the outermost wedge is, and the power that makes the edge round.</summary>
    public required double Short { get; init; }
    public required double Round { get; init; }

    /// <summary>How much later every second wedge starts.</summary>
    public required double Late { get; init; }
    public required FanStep[] Steps { get; init; }

    internal void Check(Flower flower, Action<bool, string> need)
    {
        need(flower.Hero == "fan" && Petals > 1 && Hero >= 0 && Hero < Petals, "fan: hero цветка «fan», petals больше одного, hero – номер лепестка от 0");
        need(Spread.Length == 3 && Spread.All(angle => angle > 0) && Ink is > 0 and <= 1 && Round > 0 && Short is >= 0 and < 1 && Late is >= 0 and < 1,
            "fan: spread – три угла больше нуля, ink от 0 до 1, round больше нуля, short и late от 0 до 1");
        var more = RayLines.Fewest(flower.Lines ?? []);
        need(Steps.Length > 0 && Steps.All(step => step.Lines > 1 && step.From > 0 && step.To > step.From && step.Rays >= (Petals - 1) * step.Lines + more)
            && Steps.Zip(Steps.Skip(1)).All(pair => pair.First.UpTo < pair.Second.UpTo && pair.First.Rays < pair.Second.Rays),
            "fan: в steps хотя бы две линии, to больше from, rays хватает на все линии, upTo и rays растут");
    }
}

/// <summary>The wedges of one flower cut into rays once.</summary>
internal static class FanDrawing
{
    internal readonly record struct Spot(double X, double Y, double Width);
    internal sealed record Line(Func<double, Spot> At);
    private static readonly ConditionalWeakTable<FlowerFan, Dictionary<int, DataRay[]>> Known = new();

    /// <summary>The petals without the hero, clockwise as every flower, and the hero after them.</summary>
    public static DataRay[] Of(Flower flower, int count)
    {
        var fan = flower.Fan!;
        var known = Known.GetOrCreateValue(fan);
        lock (known)
        {
            if (!known.TryGetValue(count, out var rays)) known[count] = rays = Cut(flower, fan, fan.Steps.LastOrDefault(step => step.Rays <= count) ?? fan.Steps[0], count);
            return [.. rays];
        }
    }

    private static DataRay[] Cut(Flower flower, FlowerFan fan, FanStep step, int count)
    {
        var lines = Enumerable.Range(0, fan.Petals).Where(petal => petal != fan.Hero)
            .SelectMany(petal => Enumerable.Range(0, step.Lines).Select(k => Wedge(fan, step, Math.Tau * petal / fan.Petals, k)))
            .Concat(RayLines.Whole(flower.Lines ?? [], flower.Box!, flower.Width!.Value).Select(Plain)).ToArray();
        return [.. Cut(lines, count), Hero(fan, step)];
    }

    /// <summary>Spare rays go one by one to the line whose pieces are the longest. Clockwise as every flower.</summary>
    internal static DataRay[] Cut(Line[] lines, int count)
    {
        if (count < lines.Length) throw new ArgumentOutOfRangeException(nameof(count), $"Рисунку нужно хотя бы {lines.Length} лучей.");
        var cuts = lines.Select(_ => 1).ToArray();
        var length = lines.Select(line => Far(line.At(0), line.At(1))).ToArray();
        for (var spare = count - lines.Length; spare > 0; spare--)
        {
            var best = 0;
            for (var k = 1; k < cuts.Length; k++) if (length[k] / cuts[k] > length[best] / cuts[best] + 1e-9) best = k;
            cuts[best]++;
        }
        return [.. lines.SelectMany((line, k) => Enumerable.Range(0, cuts[k]).Select(j => Piece(line, (double)j / cuts[k], (j + 1.0) / cuts[k])))
            .OrderBy(ray => Math.Round(RayLines.Place(ray), 9)).ThenBy(ray => ray.X * ray.X + ray.Y * ray.Y)];
    }

    // The hero lies along the axis of its petal. A blade is told in its half lengths: from -1 to 1 along the axis, so it goes and grows with the hero.
    private static DataRay Hero(FlowerFan fan, FanStep step)
    {
        var (turn, middle, half) = (Math.Tau * fan.Hero / fan.Petals, (step.From + step.To) / 2, (step.To - step.From) / 2);
        var blades = Enumerable.Range(0, step.Lines).Select(k => Wedge(fan, step, Math.PI / 2, k)).Select(line =>
            Piece(new(t => line.At(t) is var spot ? new((spot.X - middle) / half, spot.Y / half, spot.Width / half) : default), 0, 1)).ToArray();
        return new(Math.Sin(turn) * middle, -Math.Cos(turn) * middle, turn - Math.PI / 2, half, blades[step.Lines / 2].Width * half, 0, RayPart.Stem, true, Fan: 1, Blades: blades);
    }

    private static Line Wedge(FlowerFan fan, FanStep step, double turn, int k)
    {
        var side = 2.0 * k / (step.Lines - 1) - 1;
        var length = step.To - step.From;
        var from = step.From + (k % 2 == 1 ? length * fan.Late : 0);
        var to = step.To - length * fan.Short * Math.Pow(Math.Abs(side), fan.Round);
        return new(t =>
        {
            var r = from + (to - from) * t;
            var u = (r - step.From) / length;
            var spread = (1 - u) * (1 - u) * fan.Spread[0] + 2 * u * (1 - u) * fan.Spread[1] + u * u * fan.Spread[2];
            var a = turn + side * spread;
            return new(Math.Sin(a) * r, -Math.Cos(a) * r, 2 * r * spread / (step.Lines - 1) * fan.Ink);
        });
    }

    internal static Line Plain(DataRay ray) => new(t =>
    {
        var (along, across) = ((2 * t - 1) * ray.Half, 4 * t * (1 - t) * ray.Bend);
        return new(ray.X + Math.Cos(ray.Angle) * along - Math.Sin(ray.Angle) * across, ray.Y + Math.Sin(ray.Angle) * along + Math.Cos(ray.Angle) * across, ray.Width);
    });

    private static double Far(Spot a, Spot b) => Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y));

    internal static DataRay Piece(Line line, double from, double to)
    {
        var (a, m, b) = (line.At(from), line.At((from + to) / 2), line.At(to));
        var (x, y, angle) = ((a.X + b.X) / 2, (a.Y + b.Y) / 2, Math.Atan2(b.Y - a.Y, b.X - a.X));
        return new(x, y, angle, Far(a, b) / 2, (a.Width + b.Width) / 2, -(m.X - x) * Math.Sin(angle) + (m.Y - y) * Math.Cos(angle), RayPart.Petal, false, Taper: b.Width - a.Width);
    }
}
