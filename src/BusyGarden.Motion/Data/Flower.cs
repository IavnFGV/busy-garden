namespace BusyGarden.Motion.Data;

/// <summary>A ring of rays with crests, as many rays as asked.</summary>
public sealed record FlowerRing
{
    public required int Slots { get; init; }
    public required double Turn { get; init; }
    public required double Outer { get; init; }
    public required double Depth { get; init; }
    public required int Crests { get; init; }
    public required double CrestDepth { get; init; }
    public required double CrestPower { get; init; }

    /// <summary>Pairs of a number of rays and their width; between them the width goes evenly.</summary>
    public required double[][] Widths { get; init; }

    internal double Width(int count)
    {
        if (count <= Widths[0][0]) return Widths[0][1];
        for (var i = 1; i < Widths.Length; i++)
        {
            var (low, high) = (Widths[i - 1], Widths[i]);
            if (count <= high[0]) return low[1] + (high[1] - low[1]) * ((count - low[0]) / (high[0] - low[0]));
        }
        return Widths[^1][1] * Widths[^1][0] / count;
    }
}

/// <summary>Either along a radius (turn, from, to, width) or by points in the box of the flower.</summary>
public sealed record FlowerStem
{
    public double? Turn { get; init; }
    public double? From { get; init; }
    public double? To { get; init; }
    public double? Width { get; init; }
    public double[][]? Points { get; init; }
}

public sealed record FlowerIcon
{
    public required int UpTo { get; init; }
    public required RayBox Box { get; init; }
    public required double Width { get; init; }
    public required RayLine[] Lines { get; init; }

    /// <summary>Its lines have a second place in the bud.</summary>
    public FlowerOpening? Opens { get; init; }
}

/// <summary>The hero keeps its color with any colors of the program: icon is for the dark taskbar.</summary>
public sealed record HeroColor
{
    public required Rgba Light { get; init; }
    public required Rgba Dark { get; init; }
    public required Rgba Icon { get; init; }
    public Rgba In(bool dark) => dark ? Dark : Light;
}

/// <summary>A flower from data/flowers. The same count gives any flower the same number of rays, the stem last.</summary>
public sealed record Flower
{
    public static IReadOnlyList<Flower> All { get; } = DataFiles.Names("flowers").Select(name => Check(name, DataFiles.Read<Flower>(name))).ToArray();

    public required string Id { get; init; }
    public required string Name { get; init; }

    /// <summary>The same flower in English, without the word Busy.</summary>
    public required string English { get; init; }

    /// <summary>The name in the language of the program.</summary>
    public string Title => Tongue.Of(Name, English);

    /// <summary>The first colors of the program from data/colors.json, if their name is not the name of the flower. The user may take any others.</summary>
    public string? Pair { get; init; }

    /// <summary>"stem", "lines" when a line says it itself, "fan" for a petal of the fan, or "seeds" for the seeds in the middle.</summary>
    public required string Hero { get; init; }

    /// <summary>Without it the hero has the color of the rays.</summary>
    public HeroColor? HeroColor { get; init; }

    public FlowerRing? Ring { get; init; }
    public RayBox? Box { get; init; }
    public double? Width { get; init; }
    public RayLine[]? Lines { get; init; }

    /// <summary>Petals of any number of veins. Lines then are only what stands beside them, the hero for example.</summary>
    public FlowerPetal[]? Petals { get; init; }
    public FlowerStep[]? Steps { get; init; }

    /// <summary>Petals of wedges. It has no stem: the last ray is the petal that is the hero. Lines then are what stands in the middle.</summary>
    public FlowerFan? Fan { get; init; }

    /// <summary>A head of seeds with petals of rays around it. The stem is drawn by Lines, the last ray is all the seeds together: the hero.</summary>
    public FlowerSeeds? Seeds { get; init; }

    /// <summary>How many rays the flower and an icon that turns into it have. More than the common 48 draw an icon with solid lines.</summary>
    public int IconRays { get; init; } = RayIcon.BodyCount;
    public FlowerOpening? Opens { get; init; }
    /// <summary>It is a surface with a light inside, see Lantern. Its lines then are only for the places that draw any flower with rays.</summary>
    public FlowerLantern? Lantern { get; init; }

    /// <summary>It has two heroes, an eye and its lid, see Eye. The hero among the rays is then the eye and the stem its pupil, for the places that draw any flower with rays.</summary>
    public FlowerEye? Eye { get; init; }
    public FlowerStem? Stem { get; init; }
    public required FlowerIcon[] Icons { get; init; }

    public static Flower Get(string id) => All.FirstOrDefault(flower => flower.Id == id)
        ?? throw new KeyNotFoundException($"data/flowers: нет цветка «{id}»");

    public static Flower Parse(string name, string json) => Check(name, DataFiles.Parse<Flower>(name, json));

    /// <summary>How many rays a flower of this size has, without the stem: a big one has more veins.</summary>
    public int RaysFor(double size) => Seeds is { } seeds ? (seeds.Steps.FirstOrDefault(step => size <= step.UpTo) ?? seeds.Steps[^1]).Rays
        : Fan is { } fan ? (fan.Steps.FirstOrDefault(step => size <= step.UpTo) ?? fan.Steps[^1]).Rays
        : Steps == null ? RayIcon.BodyCount : (Steps.FirstOrDefault(step => size <= step.UpTo) ?? Steps[^1]).Rays;

    /// <summary>It has a bud and opens out of it.</summary>
    public bool HasBud => Petals != null;

    /// <summary>As many petal rays as asked and the stem after them.</summary>
    public DataRay[] Rays(int count) => Rays(count, FlowerPose.Rest);

    /// <summary>The same rays in another pose. A flower without a bud has only one.</summary>
    public DataRay[] Rays(int count, FlowerPose pose)
    {
        if (Fan != null) return FanDrawing.Of(this, count);
        if (Seeds != null) return SeedDrawing.Of(this, count);
        var petals = Petals != null ? PetalDrawing.Of(this, count).Rays(pose)
            : Ring is { } ring ? Around(ring, count) : RayLines.Cut(Lines!, Box!, Width!.Value, count);
        return [.. petals, StemRay()];
    }

    /// <summary>For every ray but the stem: -1 and 1 for the left and the right side petal, otherwise 0.</summary>
    public IReadOnlyList<int> Sides(int count) => Petals != null ? PetalDrawing.Of(this, count).Sides : new int[count];

    /// <summary>A flower with a fan or seeds has its own drawing for every size, so its icons are only for the smallest ones.</summary>
    internal bool OwnAt(double size) => (Fan != null || Seeds != null) && size > Icons[^1].UpTo;

    /// <summary>The drawing for a small size, in halves of the icon: its edges are at -1 and 1.</summary>
    public DataRay[] Icon(int size) => Icon(size, FlowerPose.Rest);

    public DataRay[] Icon(int size, FlowerPose pose)
    {
        if (OwnAt(size)) return Rays(RaysFor(size), pose);
        var icon = Icons.FirstOrDefault(item => size <= item.UpTo) ?? Icons[^1];
        return icon.Opens != null && pose != FlowerPose.Rest ? PetalDrawing.Of(icon).Rays(pose) : RayLines.Whole(icon.Lines, icon.Box, icon.Width);
    }

    private static Flower Check(string name, Flower flower)
    {
        void Need(bool right, string what) { if (!right) throw new InvalidDataException($"data/{name}: {what}"); }
        bool IsBox(RayBox? box) => box is { Center.Length: 2, Radius: > 0 };
        bool IsOpening(FlowerOpening? opens) => opens is { Throat.Length: 2, Bud.Length: 2 };
        void Points(double[][] points) =>
            Need(points.Length is 2 or 3 && points.All(point => point.Length == 2), "у линии две или три точки [x, y]");
        void Plain(RayLine line) => Need(!line.Corner && line.Width is null, "corner у линии бывает только в значках, width – ещё у героя мелкого рисунка");

        Need(!string.IsNullOrWhiteSpace(flower.Name) && !string.IsNullOrWhiteSpace(flower.English), "нужны оба имени: name и english");
        Need(flower.Hero is "stem" or "lines" or "fan" or "seeds", "hero: «stem», «lines», «fan» или «seeds»");
        Need(flower.Ring is null != (flower.Lines is null && flower.Petals is null && flower.Fan is null && flower.Seeds is null), "нужно либо ring, либо lines, petals, fan или seeds");
        Need(flower.Ring is null || flower.Ring is { Slots: > 0, Widths.Length: > 0 } && flower.Ring.Widths.All(pair => pair.Length == 2), "ring: неверные slots или widths");
        Need(flower.Box is null || IsBox(flower.Box), "box: нужны center [x, y] и radius больше нуля");
        Need(flower.Lines is null || flower.Box is not null && flower.Width > 0, "к lines нужны box и width");
        if (flower.Petals is { } petals)
        {
            Need(IsOpening(flower.Opens) && flower.Opens!.Height > 0 && flower.Box is not null, "к petals нужны box и opens: throat [x, y], bud [x, y], height");
            Need(petals.Length > 0 && petals.All(petal => petal.Veins.Length > 1 && petal.Bud.Length == petal.Veins.Length && petal.Bud.All(place => place.Length == 3)
                && petal.Veins.All(vein => vein.Length == 4 && vein.All(point => point.Length == 2))), "petals: у лепестка хотя бы две жилки по четыре точки и столько же мест в бутоне [ширина, от, до]");
            Need(flower.Steps is { Length: > 0 } && flower.Steps.All(step => step.Veins.Length == petals.Length && step.Veins.All(n => n > 0) && step is { Width: > 0, HeroWidth: > 0, Folded: > 0 })
                && flower.Steps.Zip(flower.Steps.Skip(1)).All(pair => pair.First.UpTo < pair.Second.UpTo && pair.First.Rays < pair.Second.Rays), "steps: по числу жилок на каждый лепесток, upTo и rays растут");
        }
        Need(flower.IconRays >= RayIcon.BodyCount, "iconRays: не меньше 48");
        if (flower.Petals is null) Need(flower.Steps is null && flower.Opens is null, "steps и opens бывают только с petals");
        Need(flower.Stem is null == (flower.Fan is not null || flower.Seeds is not null), "нужно одно из трёх: stem, fan или seeds");
        if (flower.Stem is { } stem)
        {
            Need(stem.Points is null
                ? stem is { Turn: not null, From: not null, To: not null, Width: > 0 }
                : flower.Box is not null && (stem.Width ?? flower.Width) > 0, "stem: нужны turn, from, to, width или points вместе с box и width");
            if (stem.Points is { } points) Points(points);
        }
        foreach (var line in flower.Lines ?? []) { Plain(line); Points(line.Points); if (line.Bud is { } bud) Points(bud); }
        Need((flower.Lines ?? []).Count(line => line.Hero) == (flower.Hero == "lines" ? 1 : 0), "hero не сходится с линиями: герой один");

        Need(flower.Hero == "fan" == (flower.Fan is not null) && (flower.Fan is null || flower is { Petals: null, Lantern: null, Eye: null, Box: not null, Width: > 0 }), "к fan нужны hero «fan», box и width, без petals, lantern и eye");
        flower.Fan?.Check(flower, Need);
        Need(flower.Hero == "seeds" == (flower.Seeds is not null) && (flower.Seeds is null || flower is { Petals: null, Fan: null, Lantern: null, Eye: null, Box: not null, Width: > 0 }), "к seeds нужны hero «seeds», box и width, без petals, fan, lantern и eye");
        flower.Seeds?.Check(flower, Need);
        flower.Lantern?.Check(Need);
        flower.Eye?.Check(flower, Need);
        Need(flower.Lantern is null || flower is { Lines: not null, HeroColor: not null }, "к lantern нужны lines и heroColor");
        Need(flower.Icons.Length > 0 && flower.Icons.Zip(flower.Icons.Skip(1)).All(pair => pair.First.UpTo < pair.Second.UpTo), "icons: нужен хотя бы один рисунок, upTo растёт");
        foreach (var icon in flower.Icons)
        {
            Need(IsBox(icon.Box) && icon.Width > 0, "icons: нужны box и width");
            foreach (var line in icon.Lines) { Plain(line.Hero ? line with { Width = null } : line); Points(line.Points); if (line.Bud is { } bud) Points(bud); }
            Need(icon.Opens is null || IsOpening(icon.Opens), "icons: у opens нужны throat и bud");
            Need(icon.Lines.Count(line => line.Hero) == 1, "icons: в каждом рисунке один герой");
        }
        return flower;
    }

    private static DataRay Radial(double a, double inner, double outer, double width, RayPart part, bool hero)
    {
        var middle = (inner + outer) / 2;
        return new(Math.Sin(a) * middle, -Math.Cos(a) * middle, a - Math.PI / 2, (outer - inner) / 2, width, 0, part, hero);
    }

    private static IEnumerable<DataRay> Around(FlowerRing ring, int count)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        for (var i = 0; i < count; i++)
        {
            var a = Math.Tau * ring.Turn + Math.Tau * ((i + .5) / count - .5 / ring.Slots);
            var crest = Math.Pow(.5 + .5 * Math.Cos(ring.Crests * a), ring.CrestPower);
            yield return Radial(a, ring.Outer - (ring.Depth + ring.CrestDepth * crest), ring.Outer, ring.Width(count), RayPart.Petal, false);
        }
    }

    private DataRay StemRay() => Stem!.Points is { } points
        ? RayLines.Whole([new() { Points = points, Hero = Hero == "stem" }], Box!, Stem.Width ?? Width!.Value)[0] with { Part = RayPart.Stem }
        : Radial(Math.Tau * Stem.Turn!.Value, Stem.From!.Value, Stem.To!.Value, Stem.Width!.Value, RayPart.Stem, Hero == "stem");
}
