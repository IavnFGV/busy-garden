using System.Text.Json;
using BusyGarden.Motion;
using BusyGarden.Motion.Data;
using Xunit;

namespace BusyGarden.Tests;

public sealed class SeedTests
{
    private static readonly Flower Flower = Flower.Get("sunflower");

    // rays.js draws the same petals and seeds, or the pages and the programs show different flowers.
    [Fact]
    public void PagesDrawTheSameSeeds()
    {
        using var file = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Reference", "seed-shapes.json")));
        foreach (var frame in file.RootElement.EnumerateArray())
        {
            RayStroke[] rays;
            if (frame.TryGetProperty("count", out var count)) rays = RaySignShape.Of(Flower, count.GetInt32());
            else
            {
                var (icon, home, p) = (MenuIconShape.Strokes(Icons.Get(frame.GetProperty("icon").GetString()!))[^1], RaySignShape.Of(Flower, 48)[^1], frame.GetProperty("p").GetDouble());
                rays = [frame.GetProperty("back").GetBoolean() ? RaySignShape.Blend(home, icon, p) : RaySignShape.Blend(icon, home, p)];
            }
            var want = frame.GetProperty("shapes").EnumerateArray().SelectMany(ray => ray.EnumerateArray()).Select(figure => figure.EnumerateArray().Select(v => v.GetDouble()).ToArray()).ToArray();
            var got = rays.SelectMany(ray => RayShape.Of(ray, .01)).Select(figure => figure.SelectMany(p => new[] { p.X, p.Y }).ToArray()).ToArray();
            Assert.Equal(want.Length, got.Length);
            foreach (var (one, other) in want.Zip(got))
            {
                Assert.Equal(one.Length, other.Length);
                for (var i = 0; i < one.Length; i++) Assert.Equal(one[i], other[i], 1e-6);
            }
        }
    }

    // The numbers of the approved mockup: seeds by the golden angle, none lies on another, all inside the petals.
    [Theory]
    [InlineData(48, 34, 12)]
    [InlineData(130, 55, 14)]
    [InlineData(300, 89, 14)]
    public void SeedsLieInASpiral(int size, int seeds, int petals)
    {
        var rays = Flower.Rays(Flower.RaysFor(size));
        var hero = rays[^1];
        Assert.True(hero is { Hero: true, Fan: 1, Part: RayPart.Stem });
        Assert.Equal(seeds, hero.Blades!.Length);
        Assert.Equal(petals, Flower.Seeds!.Steps.First(step => size <= step.UpTo).Petals);
        for (var i = 0; i < seeds; i++)
        {
            Assert.InRange(Math.Sqrt(Math.Pow(hero.Blades[i].X, 2) + Math.Pow(hero.Blades[i].Y, 2)), 0, 1);
            for (var k = 0; k < i; k++)
                Assert.True(Math.Sqrt(Math.Pow(hero.Blades[i].X - hero.Blades[k].X, 2) + Math.Pow(hero.Blades[i].Y - hero.Blades[k].Y, 2)) > hero.Blades[i].Width, $"{i} и {k}");
        }
        Assert.All(rays[..^1], ray => Assert.True(Math.Sqrt(Math.Pow(ray.X - hero.X, 2) + Math.Pow(ray.Y - hero.Y, 2)) > hero.Half));
    }

    [Fact]
    public void DownloadGrowsTheSeedsAlongTheSpiral()
    {
        double[] At(double share) => [.. new SunflowerLife().Loading(Flower, 96, new(1, 1, share, LanternDownload.Ring))[^1].Blades!.Select(blade => blade.Half)];
        var full = At(1);
        Assert.All(At(0).Zip(full), pair => Assert.True(pair.First < pair.Second / 2)); // The places are seen from the beginning.
        var half = At(.5).Zip(full).Select(pair => pair.First / pair.Second).ToArray();
        Assert.Equal(1, half[0], 9);
        Assert.InRange(half.Count(size => size > .5) / (double)half.Length, .45, .55);
        Assert.All(half.Zip(half.Skip(1)), pair => Assert.True(pair.Second <= pair.First + 1e-9));
    }

    [Theory]
    [InlineData("\"disk\": 0.5", "\"disk\": 0.7", "seeds")]
    [InlineData("\"lines\": 2", "\"lines\": 9", "steps")]
    [InlineData("\"hero\": \"seeds\"", "\"hero\": \"stem\"", "seeds")]
    public void MistakesInSeedsAreNamed(string right, string wrong, string what)
    {
        const string Good = """
            { "id": "x", "name": "x", "english": "x", "hero": "seeds", "box": { "center": [0, 0], "radius": 1 }, "width": 0.1,
              "seeds": { "center": [0, 0], "radius": 1, "from": 0.6, "to": 1, "spread": 0.8, "behind": [0.7, 0.9], "disk": 0.5, "long": 0.6, "thick": 0.6, "steps": [{ "upTo": 48, "rays": 24, "petals": 10, "lines": 2, "back": false, "seeds": 21, "width": 0.05 }] },
              "icons": [{ "upTo": 28, "box": { "center": [0, 0], "radius": 1 }, "width": 1, "lines": [{ "points": [[0, 0], [0, 1]], "hero": true }] }] }
            """;
        Assert.Equal(25, Flower.Parse("flowers/x.json", Good).Rays(24).Length);
        Assert.Contains(right, Good);
        Assert.Contains(what, Assert.Throws<InvalidDataException>(() => Flower.Parse("flowers/x.json", Good.Replace(right, wrong))).Message);
    }

    /// <summary>Its yellow is the yellow of the eye of the eyebright, so only the sunflower offers it.</summary>
    [Fact]
    public void HoneyIsOnlyForTheSunflower()
    {
        var honey = Colors.Current.Pair("honey");
        Assert.Equal([Flower], Flower.All.Where(honey.Suits));
        Assert.All(Colors.Current.Pairs.Where(pair => pair != honey), pair => Assert.All(Flower.All, flower => Assert.True(pair.Suits(flower))));
        Assert.NotEqual(honey.Light.Accent, honey.Sign(dark: false).First); // A petal may be lighter than a button.
    }
}
