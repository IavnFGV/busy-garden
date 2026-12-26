using System.Text.Json;
using BusyGarden.Motion.Data;
using Xunit;

namespace BusyGarden.Tests;

public class DataTests
{
    public static TheoryData<string, bool> PairsInThemes()
    {
        var all = new TheoryData<string, bool>();
        foreach (var pair in Colors.Current.Pairs) { all.Add(pair.Id, false); all.Add(pair.Id, true); }
        return all;
    }

    [Fact]
    public void BigFlowersHaveMoreRays()
    {
        var (daisy, iris) = (Flower.Get("daisy"), Flower.Get("iris"));
        foreach (var size in new[] { 16, 72, 180, 1000 }) Assert.Equal(48, daisy.RaysFor(size));
        Assert.Equal([48, 48, 144, 168, 216], new[] { 32, 100, 101, 200, 5000 }.Select(size => iris.RaysFor(size)));
    }

    // rays.js draws the same iris, or the pages and the programs show different flowers.
    [Fact]
    public void PagesDrawTheSameIris()
    {
        using var file = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Reference", "iris-poses.json")));
        var iris = Flower.Get("iris");
        foreach (var pose in file.RootElement.EnumerateArray())
        {
            double Of(string name) => pose.GetProperty(name).GetDouble();
            var (icon, at) = (pose.TryGetProperty("icon", out var size), new FlowerPose(Of("open"), Of("swing"), Of("lean")));
            var rays = icon ? iris.Icon(size.GetInt32(), at) : iris.Rays(pose.GetProperty("count").GetInt32(), at);
            var expected = pose.GetProperty("rays").EnumerateArray().Select(ray => ray.EnumerateArray().Select(value => value.GetDouble()).ToArray()).ToArray();
            Assert.Equal(expected.Length, rays.Length);
            foreach (var (want, ray) in expected.Zip(rays))
            {
                double[] got = [ray.X, ray.Y, Math.Sin(ray.Angle), Math.Cos(ray.Angle), ray.Half, ray.Width, ray.Bend];
                for (var k = 0; k < got.Length; k++) Assert.Equal(want[k], got[k], 1e-6);
            }
        }
    }

    [Theory, MemberData(nameof(PairsInThemes))]
    public void TextIsReadable(string id, bool dark)
    {
        var theme = dark ? Colors.Current.Themes.Dark : Colors.Current.Themes.Light;
        var pair = Colors.Current.Pair(id).In(dark);
        foreach (var ground in new[] { theme.Surface with { A = 255 }, theme.Raised })
        {
            Readable(theme.Ink, ground);
            Readable(theme.Muted, ground);
            Readable(theme.Warning, ground);
            Readable(theme.Warning, Over(theme.WarningTint, ground));
            Readable(pair.AccentText, ground);
            Readable(theme.Ink, Over(pair.Tint, ground));
        }
        Readable(pair.OnAccent, pair.Accent);
        // Lines of an icon in these colors, also under the mouse: a drawing needs less than a text.
        foreach (var ground in new[] { theme.Surface with { A = 255 }, theme.Raised, Over(theme.Line, theme.Surface with { A = 255 }) })
            foreach (var ink in new[] { pair.Accent, pair.Others, theme.Record, theme.Warning })
                Assert.True(Contrast(ink, ground) >= 3, $"{id}, {(dark ? "dark" : "light")}: icon {ink} on {ground} is {Contrast(ink, ground):0.00}");

        void Readable(Rgba text, Rgba ground) =>
            Assert.True(Contrast(text, ground) >= 4.5, $"{id}, {(dark ? "dark" : "light")}: {text} on {ground} is {Contrast(text, ground):0.00}");
    }

    [Fact]
    public void AlphaIsLastInTheFileAndFirstForWindows()
    {
        Assert.Equal(0x22171513u, Colors.Current.Themes.Light.Line.Argb);
        Assert.Equal(0xFAFBFAF8u, Colors.Current.Themes.Light.Surface.Argb);
        Assert.Equal(0xF81D1C1Bu, Colors.Current.Themes.Dark.Surface.Argb);
    }

    [Fact]
    public void TimingsAreFoundByName()
    {
        Assert.Equal(.42, Timings.Get("flight").Seconds);
        Assert.Equal(Ease.OutCubic, Timings.Get("tray-open").Ease);
        Assert.All(Timings.All.Values, timing => Assert.True(timing.Seconds > 0 && timing.Note != ""));
        Assert.Contains("polet", Assert.Throws<KeyNotFoundException>(() => Timings.Get("polet")).Message);
    }

    [Fact]
    public void TypeHasItsLadderAndSpareFonts()
    {
        var type = TypeScale.Current;
        Assert.Equal([20, 17, 15, 13], type.Sizes.All.Select(size => size.Size));
        Assert.All(type.Sizes.All, size => Assert.True(size.Size >= 13 && size.Line >= size.Size * 1.2 && type.Weights.ContainsKey(size.Weight)));
        Assert.All(new[] { type.Families.Text, type.Families.Name, type.Families.Mono }, role =>
        {
            Assert.True(role.Fonts.Count >= 2);
            Assert.Contains(role.Fonts[^1], new[] { "sans-serif", "monospace" }); // Something every system has.
        });
        Assert.Equal(["Busy Garden Petal", "Onest"], type.Files.Keys.Order());
        Assert.Equal(["Busy Garden Petal", "Onest"], type.Families.Name.Fonts.Take(2)); // A letter the first has not comes from Onest.
        Assert.Equal("Onest", type.Families.Text.Fonts[0]);
        Assert.True(type.Weights.ContainsKey(type.Wordmark.Weight));
        Assert.Equal("name", type.Wordmark.Family);
        Assert.Equal("tabular", type.Numerals);
    }

    [Theory]
    [InlineData(24)]
    [InlineData(36)]
    [InlineData(48)]
    [InlineData(72)]
    [InlineData(96)]
    public void DaisyIsTheRingItCameFrom(int count)
    {
        using var file = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Reference", "daisy-rings.json")));
        var expected = file.RootElement.GetProperty("rings").GetProperty(count.ToString()).EnumerateArray()
            .Select(ray => ray.EnumerateArray().Select(value => value.GetDouble()).ToArray()).ToArray();
        var rays = Flower.Get("daisy").Rays(count);
        Assert.Equal(expected.Length, rays.Length);
        foreach (var (want, ray) in expected.Zip(rays))
        {
            double[] got = [ray.X, ray.Y, ray.Angle, ray.Half, ray.Width];
            for (var k = 0; k < got.Length; k++) Assert.Equal(want[k], got[k], 1e-12);
            Assert.Equal(0, ray.Bend);
        }
    }

    [Theory]
    [InlineData(24)]
    [InlineData(48)]
    [InlineData(72)]
    public void EveryFlowerHasTheSameRays(int count)
    {
        Assert.True(Flower.All.Count >= 2);
        foreach (var flower in Flower.All)
        {
            var rays = flower.Rays(count);
            Assert.Equal(count + 1, rays.Length);
            Assert.Equal(RayPart.Stem, rays[^1].Part);
            Assert.All(rays[..^1], ray => Assert.Equal(RayPart.Petal, ray.Part));
            Assert.Single(rays, ray => ray.Hero);
            Assert.All(rays, ray => Assert.True(ray.Half > 0 && Math.Sqrt(ray.X * ray.X + ray.Y * ray.Y) + ray.Half + ray.Width / 2 < 1.35));
        }
    }

    [Fact]
    public void HeroesAreWhereTheyBelong()
    {
        Assert.True(Flower.Get("daisy").Rays(24)[^1].Hero);
        var beard = Flower.Get("iris").Rays(48).Single(ray => ray.Hero);
        Assert.Equal(RayPart.Petal, beard.Part);
        Assert.Equal(0, beard.X, 1e-12);
        Assert.Equal(.15, beard.Half, 1e-12);
    }

    [Fact]
    public void AnyDrawingCanBeCutIntoRays()
    {
        // An invented gate with a bent leg: no hero, no stem, and pieces of a line go one after another.
        RayLine[] lines = [new() { Points = [[0, 100], [0, 0]] }, new() { Points = [[0, 0], [60, 0]] }, new() { Points = [[60, 0], [70, 50], [60, 100]] }];
        var box = new RayBox { Center = [30, 50], Radius = 50 };
        Assert.Equal(3, RayLines.Whole(lines, box, 8).Length);
        var rays = RayLines.Cut(lines, box, 8, 24);
        Assert.Equal(24, rays.Length);
        Assert.DoesNotContain(rays, ray => ray.Hero);
        Assert.Equal(2 + 1.2, rays.Where(ray => Math.Abs(ray.Bend) < 1e-12).Sum(ray => 2 * ray.Half), 1e-9);
        Assert.Throws<ArgumentOutOfRangeException>(() => RayLines.Cut(lines, box, 8, 2));
    }

    [Fact]
    public void SmallSizesHaveTheirOwnDrawing()
    {
        var iris = Flower.Get("iris");
        Assert.Equal(6, iris.Icon(16).Length);
        Assert.Equal(7, iris.Icon(24).Length);
        Assert.All(Flower.All, flower => Assert.All(flower.Icon(16), ray => Assert.InRange(Math.Abs(ray.X) + ray.Width / 2, 0, 1)));
    }

    [Theory]
    [InlineData("""{ "id": "x" }""", "name")]
    [InlineData("""{ "id": "x", "name": "x", "english": "x", "hero": "leaf", "stem": {}, "icons": [] }""", "hero")]
    [InlineData("""{ "id": "x", "name": "x", "hero": "stem", "stem": {}, "icons": [], "leaves": 5 }""", "leaves")]
    public void MistakesInAFileAreNamed(string json, string what)
    {
        var message = Assert.Throws<InvalidDataException>(() => Flower.Parse("flowers/x.json", json)).Message;
        Assert.Contains("flowers/x.json", message);
        Assert.Contains(what, message);
    }

    // The user may put any colors on any flower, and its hero must not get lost among the rays.
    [Fact]
    public void HeroDiffersFromTheRaysInEveryPair()
    {
        foreach (var flower in Flower.All)
            foreach (var pair in Colors.Current.Pairs.Where(pair => pair.Suits(flower)))
            {
                if (flower.HeroColor is not { } hero) continue;
                Differs(hero.Light, pair.Sign(false).First, pair.Sign(false).Second);
                Differs(hero.Dark, pair.Sign(true).First, pair.Sign(true).Second);
                Differs(hero.Icon, pair.Icon.First, pair.Icon.Second);

                void Differs(Rgba color, Rgba first, Rgba second)
                {
                    for (var i = 0; i <= 20; i++)
                    {
                        byte Mix(byte a, byte b) => (byte)Math.Round(a + (b - a) * i / 20.0);
                        var ray = new Rgba(Mix(first.R, second.R), Mix(first.G, second.G), Mix(first.B, second.B));
                        Assert.True(Distance(color, ray) >= .1, $"{flower.Id}, {pair.Id}: {color} и {ray} похожи, {Distance(color, ray):0.000}");
                    }
                }
            }
    }

    // OKLab: 0.02 is hardly seen, 0.1 is another color.
    private static double Distance(Rgba a, Rgba b)
    {
        var (x, y) = (Lab(a), Lab(b));
        return Math.Sqrt(Math.Pow(x.L - y.L, 2) + Math.Pow(x.A - y.A, 2) + Math.Pow(x.B - y.B, 2));

        static (double L, double A, double B) Lab(Rgba c)
        {
            var (r, g, b) = (Line(c.R), Line(c.G), Line(c.B));
            var l = Math.Cbrt(.4122214708 * r + .5363325363 * g + .0514459945 * b);
            var m = Math.Cbrt(.2119034982 * r + .6806995451 * g + .1073969566 * b);
            var s = Math.Cbrt(.0883024619 * r + .2817188376 * g + .6299787005 * b);
            return (.2104542553 * l + .793617785 * m - .0040720468 * s, 1.9779984951 * l - 2.428592205 * m + .4505937099 * s, .0259040371 * l + .7827717662 * m - .808675766 * s);
        }
        static double Line(byte v) => v / 255.0 is var s && s <= .04045 ? s / 12.92 : Math.Pow((s + .055) / 1.055, 2.4);
    }

    private static Rgba Over(Rgba top, Rgba ground)
    {
        byte Mix(byte a, byte b) => (byte)Math.Round(b + (a - b) * top.A / 255.0);
        return new(Mix(top.R, ground.R), Mix(top.G, ground.G), Mix(top.B, ground.B));
    }

    // WCAG 2.
    private static double Contrast(Rgba a, Rgba b)
    {
        var (x, y) = (Light(a), Light(b));
        return (Math.Max(x, y) + .05) / (Math.Min(x, y) + .05);

        static double Light(Rgba c) => .2126 * Line(c.R) + .7152 * Line(c.G) + .0722 * Line(c.B);
        static double Line(byte v) => v / 255.0 is var s && s <= .04045 ? s / 12.92 : Math.Pow((s + .055) / 1.055, 2.4);
    }
}
