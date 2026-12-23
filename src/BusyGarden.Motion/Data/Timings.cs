using System.Text.Json;
using System.Text.Json.Serialization;

namespace BusyGarden.Motion.Data;

/// <summary>The curves are written down in docs/data.md. In the file: "out-cubic" and so on.</summary>
public enum Ease { Linear, Smooth, OutCubic, InCubic, InOutCubic, OutInCubic, Damped, InQuad, InExpo }

public sealed record Timing
{
    public required double Seconds { get; init; }

    [JsonConverter(typeof(EaseReader))]
    public required Ease Ease { get; init; }

    public required string Note { get; init; }

    /// <summary>The author has not approved it yet.</summary>
    public bool Proposal { get; init; }

    private sealed class EaseReader : JsonConverter<Ease>
    {
        public override Ease Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
        {
            var text = reader.GetString() ?? "";
            foreach (var ease in Enum.GetValues<Ease>())
                if (Text(ease) == text) return ease;
            throw new JsonException($"нет плавности «{text}»");
        }

        public override void Write(Utf8JsonWriter writer, Ease value, JsonSerializerOptions options) => writer.WriteStringValue(Text(value));

        private static string Text(Ease ease) => JsonNamingPolicy.KebabCaseLower.ConvertName(ease.ToString());
    }
}

public static class Timings
{
    public static IReadOnlyDictionary<string, Timing> All { get; } = DataFiles.Read<Dictionary<string, Timing>>("timings.json");

    public static Timing Get(string name) => All.TryGetValue(name, out var timing) ? timing
        : throw new KeyNotFoundException($"data/timings.json: нет времени «{name}»");
}
