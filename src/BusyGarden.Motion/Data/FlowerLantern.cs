namespace BusyGarden.Motion.Data;

/// <summary>The light of a lantern in one theme and the color of its lines when it is out.</summary>
public sealed record LanternLight
{
    public required Rgba Glow { get; init; }
    public required Rgba Grey { get; init; }
    public required double Strength { get; init; }
}

/// <summary>
/// How one icon becomes the lantern. Lines are chains of pieces with two points, or three when bent, in the box of the common icons.
/// The gold gathers into the berry, the halves of the outline become the sides and the ribs open out of them like a fan.
/// </summary>
public sealed record LanternGather
{
    public required double[][][][] Gold { get; init; }

    /// <summary>The pen of the gold; without it a little thicker than the lines.</summary>
    public double? Width { get; init; }

    /// <summary>The gold is a ball and shines at rest too, as the pupil of an eye.</summary>
    public bool Glint { get; init; }

    /// <summary>Where the stem grows from.</summary>
    public required double[] Top { get; init; }

    /// <summary>The right half of the outline from top to bottom; without the left one it is mirrored.</summary>
    public required double[][][] Right { get; init; }
    public double[][][]? Left { get; init; }

    /// <summary>A line that becomes the fold in the middle, its right half and the other one.</summary>
    public double[][][]? Seam { get; init; }
    public double[][][]? Other { get; init; }

    /// <summary>What becomes the inner ribs, if not the outline.</summary>
    public double[][][]? Inner { get; init; }
    public double[][][]? InnerLeft { get; init; }
}

/// <summary>A flower that is a surface with a light inside: a husk of ribs, a berry on the end of the stem. The format is in docs/data.md.</summary>
public sealed record FlowerLantern
{
    /// <summary>The outline of the husk from the stem to the tip: the distance from the middle and the height.</summary>
    public required double[][] Side { get; init; }
    public required double[][] Stem { get; init; }

    /// <summary>Where the middle of the berry is, inside and on the ground.</summary>
    public required double Berry { get; init; }
    public required double Ground { get; init; }

    /// <summary>The spot of light on the berry.</summary>
    public required Rgba Glint { get; init; }
    public required LanternLight Light { get; init; }
    public required LanternLight Dark { get; init; }
    public required Dictionary<string, LanternGather> Icons { get; init; }

    public LanternLight In(bool dark) => dark ? Dark : Light;

    internal void Check(Action<bool, string> need)
    {
        static bool Chain(double[][][]? chain) => chain is null || chain.Length > 0 && chain.All(piece => piece.Length is 2 or 3 && piece.All(point => point.Length == 2));
        need(Side.Length > 3 && Side.All(point => point.Length == 2) && Side[0][0] == 0 && Side[^1][0] == 0, "lantern.side: точки [от середины, высота], первая и последняя на оси");
        need(Stem.Length == 3 && Stem.All(point => point.Length == 2) && Stem[0].SequenceEqual(Side[0]), "lantern.stem: три точки, первая там, где начинается side");
        need(Light.Strength is > 0 and <= 1 && Dark.Strength is > 0 and <= 1, "lantern: strength от 0 до 1");
        foreach (var (id, icon) in Icons)
            need(icon.Top.Length == 2 && icon.Gold.Length > 0 && icon.Gold.All(Chain) && new[] { icon.Right, icon.Left, icon.Seam, icon.Other, icon.Inner, icon.InnerLeft }.All(Chain),
                $"lantern.icons.{id}: у куска линии две или три точки [x, y]");
    }
}
