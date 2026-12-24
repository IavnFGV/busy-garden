using System.IO;
using System.Windows;
using System.Windows.Media;
using BusyGarden.Motion.Data;

namespace BusyGarden.Wpf;

/// <summary>Families and sizes of data/type.json for WPF. Onest and the font of names are inside this library, the others belong to Windows.</summary>
public static class Fonts
{
    private static readonly Uri Home = Library("");

    public static FontFamily Text { get; } = Family(TypeScale.Current.Families.Text);
    public static FontFamily Name { get; } = Family(TypeScale.Current.Families.Name);
    public static FontFamily Mono { get; } = Family(TypeScale.Current.Families.Mono);

    public static FontWeight Weight(string name) => FontWeight.FromOpenTypeWeight(TypeScale.Current.Weights[name]);

    /// <summary>The licence that has to come with the font, for the page about the program.</summary>
    public static string License()
    {
        using var reader = new StreamReader(Application.GetResourceStream(Library("fonts/OFL.txt")).Stream);
        return reader.ReadToEnd();
    }

    internal static Uri Library(string path)
    {
        _ = System.IO.Packaging.PackUriHelper.UriSchemePack; // Registers pack: when there is no Application yet.
        return new($"pack://application:,,,/BusyGarden.Wpf;component/{path}");
    }

    internal static ResourceDictionary Resources()
    {
        var type = TypeScale.Current;
        var fonts = new ResourceDictionary { ["TextFont"] = Text, ["NameFont"] = Name, ["MonoFont"] = Mono };
        foreach (var (name, size) in new[] { ("Page", type.Sizes.Page), ("Section", type.Sizes.Section), ("Text", type.Sizes.Text), ("Note", type.Sizes.Note) })
        {
            fonts[name + "Size"] = size.Size;
            fonts[name + "Line"] = size.Line;
            fonts[name + "Weight"] = Weight(size.Weight);
        }
        return fonts;
    }

    private static FontFamily Family(FontRole role) => new(Home, string.Join(", ", role.Fonts.Select(font =>
        TypeScale.Current.Files.TryGetValue(font, out var file) ? $"./{Path.GetDirectoryName(file)}/#{font}" : font)));
}
