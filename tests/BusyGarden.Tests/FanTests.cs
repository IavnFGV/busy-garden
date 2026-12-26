using System.Text.Json;
using BusyGarden.Motion;
using BusyGarden.Motion.Data;
using Xunit;

namespace BusyGarden.Tests;

public sealed class FanTests
{
    private static readonly Flower Flower = Flower.Get("forget-me-not");

    // rays.js draws the same wedges, or the pages and the programs show different flowers.
    [Fact]
    public void PagesDrawTheSameFan()
    {
        using var file = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Reference", "fan-shapes.json")));
        foreach (var frame in file.RootElement.EnumerateArray())
        {
            var rays = frame.TryGetProperty("count", out var count) ? RaySignShape.Of(Flower, count.GetInt32()) : [OnTheWay(frame)];
            var want = frame.GetProperty("shapes").EnumerateArray().Select(ray => ray.EnumerateArray().Select(figure => figure.EnumerateArray().Select(v => v.GetDouble()).ToArray()).ToArray()).ToArray();
            var got = rays.Select(ray => RayShape.Of(ray, .01)).ToArray();
            Assert.Equal(want.Select(ray => ray.Length), got.Select(ray => ray.Length));
            foreach (var (one, other) in want.SelectMany(ray => ray).Zip(got.SelectMany(ray => ray)))
            {
                var flat = other.SelectMany(p => new[] { p.X, p.Y }).ToArray();
                Assert.Equal(one.Length, flat.Length);
                for (var i = 0; i < one.Length; i++) Assert.Equal(one[i], flat[i], 1e-6);
            }
        }

        static RayStroke OnTheWay(JsonElement frame)
        {
            var (icon, home) = (MenuIconShape.Strokes(Icons.Get(frame.GetProperty("icon").GetString()!))[^1], RaySignShape.Of(Flower, 48)[^1]);
            var p = frame.GetProperty("p").GetDouble();
            return frame.GetProperty("back").GetBoolean() ? RaySignShape.Blend(home, icon, p) : RaySignShape.Blend(icon, home, p);
        }
    }

    // The numbers of the approved mockup, nezabudka.html of busy-chat.
    [Theory]
    [InlineData(48, 5, .3, .96)]
    [InlineData(70, 7, .3, .96)]
    [InlineData(130, 9, .29, .97)]
    [InlineData(180, 11, .28, .98)]
    public void PetalsAreTheApprovedOnes(int size, int lines, double from, double to)
    {
        var rays = Flower.Rays(Flower.RaysFor(size));
        var hero = rays[^1];
        Assert.True(hero is { Hero: true, Fan: 1 });
        Assert.Equal(lines, hero.Blades!.Length);
        Assert.Equal(Math.Tau / 5, Math.Atan2(hero.X, -hero.Y), 9);
        // The middle blade: from the start to the edge, and at the edge thicker than in the middle of the flower.
        var middle = hero.Blades[lines / 2];
        var late = lines / 2 % 2 == 1 ? .2 : 0;
        Assert.Equal(from + (to - from) * late, Math.Sqrt(hero.X * hero.X + hero.Y * hero.Y) + (middle.X - middle.Half) * hero.Half, 9);
        Assert.Equal(to, Math.Sqrt(hero.X * hero.X + hero.Y * hero.Y) + (middle.X + middle.Half) * hero.Half, 9);
        Assert.Equal(2 * to * .42 / (lines - 1) * .56, (middle.Width + middle.Taper / 2) * hero.Half, 9);
        Assert.All(hero.Blades, blade => Assert.True(blade.Taper > 0));
        // The other petals are the same fans: the top one, straight up, has the wedge of the same size.
        var top = rays.Where(ray => !ray.Hero && Math.Abs(ray.X) < 1e-9 && ray.Y < -.2).ToArray();
        Assert.Equal(to, top.Max(ray => -ray.Y + ray.Half), 9);
        Assert.Equal((middle.Width + middle.Taper / 2) * hero.Half, top.Max(ray => ray.Width + ray.Taper / 2), 9);
    }

    [Fact]
    public void FanClosesIntoTheHeroOfAnIcon()
    {
        var home = RaySignShape.Of(Flower, 48)[^1];
        foreach (var icon in Icons.All)
        {
            var line = MenuIconShape.Strokes(icon)[^1];
            for (var i = 0; i <= 20; i++)
                Assert.All(RayShape.Of(RaySignShape.Blend(line, home, i / 20.0)).SelectMany(figure => figure), p => Assert.True(Math.Abs(p.X) < 1.4 && Math.Abs(p.Y) < 1.4));
            // No jump at either end, whichever way the line lies.
            Close(RayShape.Of(home), RayShape.Of(RaySignShape.Blend(line, home, 1 - 1e-7)));
            Close(RayShape.Of(home), RayShape.Of(RaySignShape.Blend(home, line, 1e-7)));
            Assert.All(RayShape.Of(RaySignShape.Blend(line, home, 1e-7)).SelectMany(figure => figure), p => Assert.True(FromLine(p, line) <= line.Width / 2 + 1e-4));
        }

        static void Close((double X, double Y)[][] a, (double X, double Y)[][] b)
        {
            // Two halves of a corner are as good as one straight line, so only the places are compared.
            foreach (var (from, to) in new[] { (a, b), (b, a) })
                Assert.All(from.SelectMany(figure => figure), p => Assert.True(to.SelectMany(figure => figure).Min(q => Math.Abs(p.X - q.X) + Math.Abs(p.Y - q.Y)) < .1));
        }

        static double FromLine((double X, double Y) p, RayStroke ray)
        {
            var (c, s) = (Math.Cos(ray.Angle), Math.Sin(ray.Angle));
            (double X, double Y) At(double along, double across) => (ray.X + c * along - s * across, ray.Y + s * along + c * across);
            var way = ray.Along != 0 || ray.Across != 0 ? new[] { At(-ray.Half, 0), At(ray.Along, ray.Across), At(ray.Half, 0) }
                : Enumerable.Range(0, 9).Select(i => i / 8.0).Select(t => At((2 * t - 1) * ray.Half, 4 * t * (1 - t) * ray.Bend)).ToArray();
            return way.Zip(way.Skip(1)).Min(part =>
            {
                var (a, b) = part;
                var (dx, dy) = (b.X - a.X, b.Y - a.Y);
                var t = dx * dx + dy * dy is > 0 and var far ? Math.Clamp(((p.X - a.X) * dx + (p.Y - a.Y) * dy) / far, 0, 1) : 0;
                return Math.Sqrt(Math.Pow(p.X - a.X - dx * t, 2) + Math.Pow(p.Y - a.Y - dy * t, 2));
            });
        }
    }

    [Fact]
    public void OnlyFansAndSeedsNeedAShape()
    {
        foreach (var flower in Flower.All.Where(flower => flower is { Fan: null, Seeds: null }))
            Assert.All(RaySignShape.Of(flower, flower.RaysFor(180)).Concat(Icons.All.SelectMany(icon => MenuIconMorph.Frame(flower, icon, .5))), ray => Assert.False(RayShape.Needed(ray)));
        Assert.All(Icons.All, icon => Assert.All(MenuIconMorph.Frame(Flower, icon, 0), ray => Assert.False(RayShape.Needed(ray))));
    }

    [Theory]
    [InlineData("\"hero\": 1", "\"hero\": 5", "fan")]
    [InlineData("\"ink\": 0.56", "\"ink\": 0", "fan")]
    [InlineData("\"lines\": 11", "\"lines\": 40", "steps")]
    [InlineData("\"hero\": \"fan\"", "\"hero\": \"stem\"", "fan")]
    [InlineData("\"width\": 8,", "\"width\": 8, \"stem\": { \"turn\": 0, \"from\": 0, \"to\": 1, \"width\": 1 },", "stem")]
    public void MistakesInAFanAreNamed(string right, string wrong, string what)
    {
        const string Good = """
            { "id": "x", "name": "x", "english": "x", "hero": "fan", "box": { "center": [0, 0], "radius": 1 }, "width": 8,
              "fan": { "petals": 5, "hero": 1, "spread": [0.24, 0.64, 0.42], "ink": 0.56, "short": 0.2, "round": 2.6, "late": 0.2, "steps": [{ "upTo": 48, "rays": 48, "lines": 11, "from": 0.3, "to": 0.96 }] },
              "icons": [{ "upTo": 28, "box": { "center": [0, 0], "radius": 1 }, "width": 1, "lines": [{ "points": [[0, 0], [0, 1]], "hero": true }] }] }
            """;
        Assert.Equal(49, Flower.Parse("flowers/x.json", Good).Rays(48).Length);
        Assert.Contains(right, Good);
        Assert.Contains(what, Assert.Throws<InvalidDataException>(() => Flower.Parse("flowers/x.json", Good.Replace(right, wrong))).Message);
    }
}
