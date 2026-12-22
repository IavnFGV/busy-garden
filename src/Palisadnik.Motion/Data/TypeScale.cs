using System.Text.Json.Serialization;

namespace Palisadnik.Motion.Data;

public enum ChoiceState { Proposed, Approved }

/// <summary>Fonts in the order to try them, for every system at once: Windows passes over the names it does not know, and so does a browser.</summary>
public sealed record FontRole
{
    public required IReadOnlyList<string> Fonts { get; init; }

    [JsonConverter(typeof(JsonStringEnumConverter<ChoiceState>))]
    public required ChoiceState State { get; init; }
}

public sealed record FontRoles
{
    public required FontRole Text { get; init; }

    /// <summary>The name of a program beside its flower: letters of rays, see <see cref="Letters"/>. Not for text.</summary>
    public required FontRole Name { get; init; }

    public required FontRole Mono { get; init; }
}

public sealed record TextSize
{
    public required double Size { get; init; }
    public required double Line { get; init; }
    public required string Weight { get; init; }
    public required string Note { get; init; }
}

public sealed record TextSizes
{
    public required TextSize Page { get; init; }
    public required TextSize Section { get; init; }
    public required TextSize Text { get; init; }
    public required TextSize Note { get; init; }

    [JsonIgnore]
    public IReadOnlyList<TextSize> All => [Page, Section, Text, Note];
}

/// <summary>The size of the letters of a name for a flower of the size Sign.</summary>
public sealed record Wordmark
{
    public required string Family { get; init; }
    public required string Weight { get; init; }
    public required double Size { get; init; }
    public required double Sign { get; init; }

    /// <summary>In a smaller size the gaps between the rays close, and the name takes the family Below.</summary>
    public required double Smallest { get; init; }
    public required string Below { get; init; }
}

public sealed record TypeScale
{
    public static TypeScale Current { get; } = DataFiles.Read<TypeScale>("type.json");

    public required FontRoles Families { get; init; }

    /// <summary>Fonts that come with the library: name and file in data/. The others belong to the system.</summary>
    public required IReadOnlyDictionary<string, string> Files { get; init; }

    public required IReadOnlyDictionary<string, int> Weights { get; init; }
    public required TextSizes Sizes { get; init; }

    /// <summary>"tabular": digits of one width in timers and columns.</summary>
    public required string Numerals { get; init; }

    public required Wordmark Wordmark { get; init; }
}
