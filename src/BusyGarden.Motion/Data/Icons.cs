using System.Collections.Concurrent;
using System.Text.Json.Serialization;

namespace BusyGarden.Motion.Data;

[JsonConverter(typeof(JsonStringEnumConverter<IconClass>))]
public enum IconClass { Program, Object, Action, Frame }

/// <summary>Colors of the theme an icon may have instead of the color of the text. All of them are seen on the surfaces of a window.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<IconColor>))]
public enum IconColor { Record, Warning, Accent, Others }

/// <summary>A drawing with a meaning, from data/icons.json or from the program itself. The rules are in style/icons.md.</summary>
public sealed class RayIcon
{
    public const int BodyCount = 48;

    public required string Id { get; init; }
    public required IconClass Class { get; init; }

    /// <summary>What the tooltip and the screen reader say.</summary>
    public required string Name { get; init; }

    /// <summary>A program with icons of its own in one language may leave it out.</summary>
    public string? English { get; init; }
    public string Title => Tongue.Of(Name, English ?? Name);

    /// <summary>Its own color at rest, if the color itself says something: red is a recording.</summary>
    public IconColor? Color { get; init; }

    /// <summary>Only for a drawing that does not fit the common box.</summary>
    public RayBox? Box { get; init; }

    /// <summary>Half the length of a short ray, for a long outline: with the common one it looks pale.</summary>
    public double? Dash { get; init; }

    /// <summary>The body and one hero. The body turns into 48 short rays along its lines, or into more that touch: then the lines are solid.</summary>
    public RayLine[]? Lines { get; init; }

    /// <summary>The 48 short rays by hand, if those along the lines are not good enough, and the hero after them; each x, y, turn from the vertical, half length.</summary>
    public double[][]? Rays { get; init; }

    /// <summary>The cross and the like stand still under the mouse.</summary>
    [JsonIgnore]
    public bool Blooms => Class != IconClass.Frame;

    [JsonIgnore]
    internal IconHand Hand { get; set; } = null!;

    /// <summary>48 rays of the body and the hero after them; 1 is the radius of the flower.</summary>
    public DataRay[] Strokes() => Strokes(BodyCount);

    /// <summary>The same drawing of that many rays and the hero after them. More than 48 lie end to end, and those of thick strokes always do.</summary>
    public DataRay[] Strokes(int count)
    {
        // Thick strokes need even ends, so their rays touch in any number.
        if (Lines != null && (count > BodyCount || count == BodyCount && Rays == null && Lines.All(line => line.Width != null)))
        {
            var own = Box ?? Hand.Box;
            var whole = RayLines.Cut(Lines, own, Hand.Width * own.Radius / Hand.Box.Radius, count + 1);
            return [.. whole.Where(ray => !ray.Hero), whole.Single(ray => ray.Hero) is var ray ? ray with { Width = ray.Width * Hand.HeroScale, Part = RayPart.Stem } : default];
        }
        var few = Few();
        return count == BodyCount ? few : [.. Enumerable.Range(0, count).Select(i => few[(int)((long)i * BodyCount / count)]), few[^1]];
    }

    private DataRay[] Few()
    {
        var box = Box ?? Hand.Box;
        var (width, scale) = (Hand.Width / Hand.Box.Radius, box.Radius);
        if (Rays is { } rays)
            return rays.Select((ray, i) => new DataRay((ray[0] - box.Center[0]) / scale, (ray[1] - box.Center[1]) / scale, ray[2] - Math.PI / 2,
                ray[3] / scale, Width(i == BodyCount), 0, i == BodyCount ? RayPart.Stem : RayPart.Petal, i == BodyCount)).ToArray();

        var pieces = Lines!.Where(line => !line.Hero).SelectMany(line => (line.Mirror ? [line.Points, Mirrored(line.Points)] : new[] { line.Points })
            .SelectMany(points => Straight(points, line.Width))).ToArray();
        var total = pieces.Sum(piece => piece.Length);
        var strokes = new DataRay[BodyCount + 1];
        for (var i = 0; i < BodyCount; i++)
        {
            var (at, k) = ((i + .5) / BodyCount * total, 0);
            while (k < pieces.Length - 1 && at > pieces[k].Length) at -= pieces[k++].Length;
            var t = pieces[k].Length > 0 ? Math.Clamp(at / pieces[k].Length, 0, 1) : 0;
            strokes[i] = Ray(pieces[k], t, (Dash ?? Hand.Dash) / Hand.Box.Radius, false);
        }
        var hero = RayLines.Whole(Lines!.Where(line => line.Hero), box, Hand.Width * scale / Hand.Box.Radius)[0];
        strokes[^1] = hero with { Width = hero.Width * Hand.HeroScale, Part = RayPart.Stem };
        return strokes;

        double Width(bool hero) => hero ? width * Hand.HeroScale : width;
        double[][] Mirrored(double[][] line) => line.Select(p => new[] { 2 * box.Center[0] - p[0], p[1] }).ToArray();
        DataRay Ray(Piece piece, double t, double half, bool hero) => new(
            (piece.X0 + (piece.X1 - piece.X0) * t - box.Center[0]) / scale, (piece.Y0 + (piece.Y1 - piece.Y0) * t - box.Center[1]) / scale,
            Math.Atan2(piece.Y1 - piece.Y0, piece.X1 - piece.X0), half, piece.Width / scale ?? Width(hero), 0, hero ? RayPart.Stem : RayPart.Petal, hero);
    }

    internal RayIcon Check(string file, IconHand hand)
    {
        void Need(bool right, string what) { if (!right) throw new InvalidDataException($"{file}, значок «{Id}»: {what}"); }
        Need(!string.IsNullOrWhiteSpace(Id) && Id.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9' or '-'), "id из латинских букв, цифр и дефиса");
        Need(!string.IsNullOrWhiteSpace(Name), "нет имени");
        Need(Enum.IsDefined(Class), "неизвестный класс");
        Need(Color is null || Enum.IsDefined(Color.Value), "неизвестный цвет");
        Need(Box is null or { Center.Length: 2, Radius: > 0 }, "box: нужны center [x, y] и radius больше нуля");
        Need(Dash is null or > 0, "dash больше нуля");
        Need(Lines is not null || Rays is not null, "нужны lines или rays");
        if (Rays is { } rays)
            Need(rays.Length == BodyCount + 1 && rays.All(ray => ray is { Length: 4 } && ray[3] > 0), "rays: 48 лучей и герой, у каждого x, y, поворот, половина длины");
        if (Lines is { } lines)
        {
            Need(lines.All(line => line.Points is { Length: 2 or 3 } points && points.All(p => p is { Length: 2 })), "у линии две или три точки [x, y]");
            Need(lines.Count(line => line.Hero) == 1, "нужен ровно один герой");
            Need(lines.Single(line => line.Hero) is { Mirror: false } hero && hero.Points.Length == (hero.Corner ? 3 : 2), "герой – прямая линия или с одним изломом (corner и три точки)");
            Need(lines.All(line => (line.Hero || !line.Corner) && line.Width is null or > 0), "corner бывает только у героя, width больше нуля");
            Need(lines.All(line => !line.Points[0].SequenceEqual(line.Points[^1])), "у линии совпали концы");
            Need(lines.Length > 1, "кроме героя нужна хотя бы одна линия");
        }
        Hand = hand;
        return this;
    }

    private static IEnumerable<Piece> Straight(double[][] p, double? width)
    {
        if (p.Length == 2) return [new(p[0][0], p[0][1], p[1][0], p[1][1], width)];
        const int parts = 8;
        double[] At(int i)
        {
            var t = (double)i / parts;
            return [.. Enumerable.Range(0, 2).Select(k => (1 - t) * (1 - t) * p[0][k] + 2 * t * (1 - t) * p[1][k] + t * t * p[2][k])];
        }
        return Enumerable.Range(0, parts).Select(i => (A: At(i), B: At(i + 1))).Select(pair => new Piece(pair.A[0], pair.A[1], pair.B[0], pair.B[1], width));
    }

    private readonly record struct Piece(double X0, double Y0, double X1, double Y1, double? Width)
    {
        public double Length => Math.Sqrt((X1 - X0) * (X1 - X0) + (Y1 - Y0) * (Y1 - Y0));
    }

    public static implicit operator RayIcon(MenuIcon icon) => Icons.Get(icon);
}

/// <summary>The hand all icons are drawn with: a program gives only lines and the hero.</summary>
internal sealed record IconHand
{
    public required RayBox Box { get; init; }
    public required double Width { get; init; }
    public required double HeroScale { get; init; }
    public required double Dash { get; init; }
    public required RayIcon[] Icons { get; init; }
}

public static class Icons
{
    private static readonly IconHand Hand = DataFiles.Read<IconHand>("icons.json");
    private static readonly ConcurrentDictionary<string, RayIcon> Known = Read();

    /// <summary>The box and the pen of the common icons.</summary>
    internal static (RayBox Box, double Width) Common => (Hand.Box, Hand.Width);

    /// <summary>Units of a common icon in the radius of the flower it becomes.</summary>
    public static double Radius => Hand.Box.Radius;

    public static IReadOnlyList<RayIcon> All => [.. Known.Values.OrderBy(icon => icon.Class).ThenBy(icon => icon.Id, StringComparer.Ordinal)];

    public static RayIcon Get(string id) => Known.GetValueOrDefault(id)
        ?? throw new KeyNotFoundException($"Нет значка «{id}» ни в data/icons.json, ни среди значков программы");

    public static RayIcon Get(MenuIcon icon) => Get(icon == MenuIcon.OpenFile ? "open-file" : icon.ToString().ToLowerInvariant());

    /// <summary>Icons of the program itself, before its first window: a JSON list in the format of icons.json.</summary>
    /// <param name="replace">Ids of known icons this program draws in its own way. Any other known id is an error.</param>
    public static IReadOnlyList<RayIcon> Register(string json, params string[] replace)
    {
        const string file = "значки программы";
        var icons = DataFiles.Parse<RayIcon[]>(file, json).Select(icon => icon.Check(file, Hand)).ToArray();
        Unique(file, icons);
        foreach (var id in replace)
            if (!Known.ContainsKey(id) || icons.All(icon => icon.Id != id)) throw new InvalidDataException($"{file}: заменять «{id}» нечем или нечего");
        foreach (var icon in icons)
            if (Known.ContainsKey(icon.Id) && !replace.Contains(icon.Id))
                throw new InvalidDataException($"{file}: «{icon.Id}» уже есть. Если это замена, назовите его в replace");
        foreach (var icon in icons) Known[icon.Id] = icon;
        return icons;
    }

    private static ConcurrentDictionary<string, RayIcon> Read()
    {
        foreach (var icon in Hand.Icons) icon.Check("data/icons.json", Hand);
        Unique("data/icons.json", Hand.Icons);
        return new(Hand.Icons.ToDictionary(icon => icon.Id));
    }

    private static void Unique(string file, RayIcon[] icons)
    {
        if (icons.GroupBy(icon => icon.Id).FirstOrDefault(group => group.Count() > 1) is { } twice)
            throw new InvalidDataException($"{file}: «{twice.Key}» записан дважды");
    }
}
