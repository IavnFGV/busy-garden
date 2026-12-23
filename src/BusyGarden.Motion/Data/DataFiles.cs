using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace BusyGarden.Motion.Data;

/// <summary>Reads the JSON files of data/, which travel inside the assembly.</summary>
internal static class DataFiles
{
    private static readonly Assembly Home = typeof(DataFiles).Assembly;

    // An unknown or missing field is a mistake in the file, not something to pass over.
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    public static IEnumerable<string> Names(string folder) =>
        Home.GetManifestResourceNames().Where(name => name.StartsWith(folder + "/", StringComparison.Ordinal)).Order(StringComparer.Ordinal);

    public static T Read<T>(string name)
    {
        using var file = Home.GetManifestResourceStream(name) ?? throw new InvalidDataException($"data/{name}: нет такого файла");
        using var reader = new StreamReader(file);
        return Parse<T>(name, reader.ReadToEnd());
    }

    public static T Parse<T>(string name, string json)
    {
        try
        {
            return JsonSerializer.Deserialize<T>(json, Options) ?? throw new InvalidDataException($"data/{name}: файл пуст");
        }
        catch (JsonException e)
        {
            throw new InvalidDataException($"data/{name}: {e.Message}", e);
        }
    }
}
