using System.Text.Json.Serialization;

namespace BusyGarden.Motion.Data;

/// <summary>What stands around the eye: the small drawing from icons, only the edge of the petals, or all the veins.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<EyeDrawing>))]
public enum EyeDrawing { Icon, Rim, Veins }

/// <summary>The eye up to a size. All but Reach are in the numbers of the drawing: Y from the middle of its box, Spot and Pupil are radiuses, Half and Top are the lid.</summary>
public sealed record EyeSize
{
    public required int UpTo { get; init; }
    public required EyeDrawing Drawing { get; init; }

    /// <summary>Half of the side of the square it is drawn in, in units of the flower.</summary>
    public required double Reach { get; init; }
    public required double Y { get; init; }
    public required double Spot { get; init; }
    public required double Pupil { get; init; }
    public required double Half { get; init; }
    public required double Top { get; init; }
    public required double Width { get; init; }

    /// <summary>A small eye dozes with a lower lid, or it looks almost open. Without it the lid is the common one.</summary>
    public double? Drowsy { get; init; }
}

/// <summary>Who the two heroes are in one icon, in its box. Lines are chains of pieces with two points, or three when bent.</summary>
public sealed record EyeGather
{
    /// <summary>A circle that is the eye: x, y, radius; its hole becomes the pupil. Without it the eye is the hero of the icon.</summary>
    public double[]? Ring { get; init; }

    /// <summary>What becomes the lid, from its left end to the right one.</summary>
    public required double[][][] Lid { get; init; }

    /// <summary>What becomes the petals. Without it all lines of the icon that are not a hero, and with Ring also its old hero; none at all: the petals come out of the eye.</summary>
    public double[][][]? Lines { get; init; }

    /// <summary>Short lines that are drawn into the edge of a petal.</summary>
    public double[][][]? Dashes { get; init; }

    /// <summary>The author has not approved it yet.</summary>
    public bool Proposal { get; init; }
}

/// <summary>A flower with two heroes: a yellow eye with a pupil and one lid over it. The format is in docs/data.md.</summary>
public sealed record FlowerEye
{
    /// <summary>The color of the pupil.</summary>
    public required Rgba Ink { get; init; }

    /// <summary>How far the lid is open while nothing happens.</summary>
    public required double Drowsy { get; init; }

    /// <summary>No line of an icon is thinner, in units of the window.</summary>
    public required double Pen { get; init; }

    /// <summary>How many times the eye of an icon is thicker than its lines.</summary>
    public required double HeroScale { get; init; }
    public required EyeSize[] Sizes { get; init; }

    /// <summary>Keys of its life in an icon and of those in the header: share of the time, lid, x, y.</summary>
    public required double[][] Glance { get; init; }
    public required double[][][] Turns { get; init; }
    public required Dictionary<string, EyeGather> Icons { get; init; }

    internal void Check(Flower flower, Action<bool, string> need)
    {
        static bool Chain(double[][][]? chain) => chain is null || chain.All(piece => piece.Length is 2 or 3 && piece.All(point => point.Length == 2));
        static bool Life(double[][] keys) => keys.Length > 1 && keys.All(key => key.Length == 4) && keys[0].SequenceEqual([0, 1, 0, 0]) && keys[^1].SequenceEqual([1, 1, 0, 0])
            && keys.Zip(keys.Skip(1)).All(pair => pair.First[0] < pair.Second[0]);
        need(flower is { Petals: not null, Lines: not null, HeroColor: not null }, "к eye нужны petals, lines и heroColor");
        var rim = flower.Lines!.Where(line => !line.Hero).ToArray();
        need(rim.Length > 0 && rim.All(line => line.Mirror) && rim.Zip(rim.Skip(1)).All(pair => pair.First.Points[^1].SequenceEqual(pair.Second.Points[0]))
            && rim[0].Points[0][0] == flower.Box!.Center[0] && rim[^1].Points[^1][0] == flower.Box.Center[0], "к eye нужен край лепестков: lines с mirror одна за другой, от оси до оси");
        need(Drowsy is > 0 and < 1 && Pen > 0 && HeroScale > 0, "eye: drowsy от 0 до 1, pen и heroScale больше нуля");
        need(Sizes.Length > 0 && Sizes.Zip(Sizes.Skip(1)).All(pair => pair.First.UpTo < pair.Second.UpTo) && Sizes.Count(size => size.Drawing == EyeDrawing.Rim) == 1
            && Sizes.All(size => size is { Reach: > 0, Pupil: > 0, Half: > 0, Width: > 0 } && size.Spot > size.Pupil && size.Drowsy is null or > 0 and < 1), "eye.sizes: upTo растёт, один размер с drawing «rim», зрачок меньше глазка, drowsy от 0 до 1");
        need(Life(Glance) && Turns.Length > 0 && Turns.All(Life), "eye: движение начинается с [0, 1, 0, 0] и кончается [1, 1, 0, 0], время растёт");
        foreach (var (id, icon) in Icons)
            need(icon.Lid.Length > 0 && Chain(icon.Lid) && Chain(icon.Lines) && Chain(icon.Dashes) && icon.Ring is null or { Length: 3 },
                $"eye.icons.{id}: у куска линии две или три точки [x, y], у ring – x, y и радиус");
    }
}
