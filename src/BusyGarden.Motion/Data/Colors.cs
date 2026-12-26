using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace BusyGarden.Motion.Data;

/// <summary>A color as in CSS: #RRGGBB or #RRGGBBAA. XAML writes the alpha first, so take Argb there and not the text.</summary>
[JsonConverter(typeof(Reader))]
public readonly record struct Rgba(byte R, byte G, byte B, byte A = 255)
{
    public uint Argb => (uint)A << 24 | (uint)R << 16 | (uint)G << 8 | B;

    public static Rgba Parse(string text)
    {
        if (text.Length is not (7 or 9) || text[0] != '#' ||
            !uint.TryParse(text.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var value))
            throw new JsonException($"«{text}» не цвет, нужно #RRGGBB или #RRGGBBAA");
        if (text.Length == 7) value = value << 8 | 255;
        return new((byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value);
    }

    private sealed class Reader : JsonConverter<Rgba>
    {
        public override Rgba Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) => Parse(reader.GetString() ?? "");
        public override void Write(Utf8JsonWriter writer, Rgba value, JsonSerializerOptions options) =>
            writer.WriteStringValue($"#{value.R:X2}{value.G:X2}{value.B:X2}{(value.A == 255 ? "" : value.A.ToString("X2"))}");
    }
}

/// <summary>Neutral colors and colors of states, the same in all programs.</summary>
public sealed record ThemeColors
{
    public required Rgba Surface { get; init; }
    public required Rgba Raised { get; init; }
    public required Rgba Ink { get; init; }
    public required Rgba Muted { get; init; }
    public required Rgba Line { get; init; }
    public required Rgba Record { get; init; }
    public required Rgba Warning { get; init; }
    public required Rgba WarningTint { get; init; }
}

public sealed record Themes
{
    public required ThemeColors Light { get; init; }
    public required ThemeColors Dark { get; init; }
}

/// <summary>The colors of one program in one theme. Hero is null when the hero has the color of the rays.</summary>
public sealed record PairColors
{
    public required Rgba Accent { get; init; }
    public required Rgba OnAccent { get; init; }
    public required Rgba Tint { get; init; }
    public required Rgba Others { get; init; }
    public required Rgba AccentText { get; init; }

    /// <summary>The colors of the flower when they are too light for a button or a text. Without them it has the two above.</summary>
    public IconColors? Sign { get; init; }
}

public sealed record IconColors
{
    public required Rgba First { get; init; }
    public required Rgba Second { get; init; }
}

public enum PairEnd { Accent, Others }

public sealed record ColorPair
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string English { get; init; }
    public string Title => Tongue.Of(Name, English);
    public required PairColors Light { get; init; }
    public required PairColors Dark { get; init; }
    public required IconColors Icon { get; init; }

    /// <summary>The author has not approved it yet.</summary>
    public bool Proposal { get; init; }

    /// <summary>Which of the two colors the sign has at its left side.</summary>
    [JsonConverter(typeof(JsonStringEnumConverter<PairEnd>))]
    public PairEnd StartsWith { get; init; }

    /// <summary>The flower these colors belong to: another one may have a hero of the same color, so it does not offer them.</summary>
    public string? Only { get; init; }

    public bool Suits(Flower flower) => Only is null || Only == flower.Id;

    public PairColors In(bool dark) => dark ? Dark : Light;

    public (Rgba First, Rgba Second) Sign(bool dark) => In(dark).Sign is { } own ? (own.First, own.Second) :
        StartsWith == PairEnd.Accent ? (In(dark).Accent, In(dark).Others) : (In(dark).Others, In(dark).Accent);
}

public sealed record Colors
{
    public static Colors Current { get; } = DataFiles.Read<Colors>("colors.json");

    public required Themes Themes { get; init; }
    public required IReadOnlyList<ColorPair> Pairs { get; init; }

    /// <summary>The pairs whose first icon colors make the rainbow, one after another and round again.</summary>
    public required IReadOnlyList<string> Rainbow { get; init; }

    /// <summary>A color of the rainbow. The place goes round: 0 and 1 are the same.</summary>
    public Rgba RainbowAt(double place)
    {
        var at = (place - Math.Floor(place)) * Rainbow.Count;
        var (from, to) = (Pair(Rainbow[(int)at % Rainbow.Count]).Icon.First, Pair(Rainbow[((int)at + 1) % Rainbow.Count]).Icon.First);
        byte Mix(byte a, byte b) => (byte)Math.Round(a + (b - a) * (at - Math.Floor(at)));
        return new(Mix(from.R, to.R), Mix(from.G, to.G), Mix(from.B, to.B));
    }

    public ColorPair Pair(string id) => Pairs.FirstOrDefault(pair => pair.Id == id)
        ?? throw new KeyNotFoundException($"data/colors.json: нет пары «{id}»");
}
