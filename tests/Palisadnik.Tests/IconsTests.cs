using System.Text.Json;
using Palisadnik.Motion;
using Palisadnik.Motion.Data;
using Xunit;

namespace Palisadnik.Tests;

public sealed class IconsTests
{
    private const string Own = """
        [{ "id": "test-own", "class": "action", "name": "Проба", "lines": [
          { "points": [[-0.5, 0.5], [0, -0.5], [0.5, 0.5]] }, { "points": [[-0.2, 0.2], [0.2, 0.2]], "hero": true }] }]
        """;

    [Fact]
    public void OldIconsLookTheSame()
    {
        using var reference = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Reference", "menu-icons.json")));
        foreach (var icon in Enum.GetValues<MenuIcon>())
        {
            var expected = reference.RootElement.GetProperty(icon.ToString()).EnumerateArray()
                .Select(ray => ray.EnumerateArray().Select(value => value.GetDouble()).ToArray()).ToArray();
            var rays = MenuIconShape.Strokes(icon);
            Assert.Equal(expected.Length, rays.Length);
            for (var i = 0; i < rays.Length; i++)
                foreach (var (was, now) in expected[i].Zip(new[] { rays[i].X, rays[i].Y, rays[i].Angle, rays[i].Half, rays[i].Width }))
                    Assert.True(Math.Abs(was - now) < 1e-5, $"{icon}, {i}: {was} {now}");
        }
    }

    [Fact]
    public void EveryIconIsWholeAndInsideItsBox()
    {
        Assert.All(Icons.All, icon =>
        {
            var rays = icon.Strokes();
            Assert.Equal(49, rays.Length);
            Assert.True(rays[^1].Hero);
            Assert.Single(rays, ray => ray.Hero);
            Assert.All(rays, ray => Assert.True(Math.Abs(ray.X) < 1.2 && Math.Abs(ray.Y) < 1.2 && ray.Half > 0));
        });
        Assert.Equal(IconClass.Frame, Icons.Get("close").Class);
        Assert.Throws<KeyNotFoundException>(() => Icons.Get("no-such-icon"));
    }

    [Fact]
    public void ManyRaysMakeSolidLines()
    {
        Assert.All(Icons.All, icon =>
        {
            Assert.NotNull(icon.Lines);
            var rays = icon.Strokes(216);
            Assert.Equal(217, rays.Length);
            Assert.True(rays[^1].Hero && rays.Count(ray => ray.Hero) == 1);
            // Every end lies on the end of another ray or is the end of a line of the drawing.
            (double X, double Y) End(DataRay ray, int side) => (ray.X + side * ray.Half * Math.Cos(ray.Angle), ray.Y + side * ray.Half * Math.Sin(ray.Angle));
            var ends = rays[..^1].SelectMany(ray => new[] { End(ray, -1), End(ray, 1) }).ToArray();
            var loose = ends.Where((a, i) => !ends.Where((b, k) => k != i && Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y) < 1e-6).Any()).Count();
            Assert.True(loose <= 2 * icon.Lines!.Length, $"{icon.Id}: {loose}");
            Assert.All(rays, ray => Assert.True(Math.Abs(ray.X) < 1.2 && Math.Abs(ray.Y) < 1.2 && ray.Half > 0));
        });
    }

    [Fact]
    public void FrameIconsStandStill()
    {
        var policy = new RayMotion();
        var (close, settings) = (new MenuHoverMotion(Flower.Get("iris"), MenuIcon.Close, policy), new MenuHoverMotion(Flower.Get("iris"), MenuIcon.Settings, policy));
        close.Hover(true, 0);
        settings.Hover(true, 0);
        Assert.False(close.Moving(.1));
        Assert.True(settings.Moving(.1));
    }

    [Fact]
    public void ProgramAddsItsOwnIcon()
    {
        var own = Assert.Single(Icons.Register(Own));
        Assert.Same(own, Icons.Get("test-own"));
        Assert.Equal(MenuIconShape.Strokes(MenuIcon.Back)[0].Width, own.Strokes()[0].Width, 9);
        Assert.Equal(217, MenuIconMorph.Frame(Flower.Get("iris"), own, .5).Length);
        Assert.Equal(49, MenuIconMorph.Frame(Flower.Get("daisy"), own, .5).Length);
        Assert.Throws<InvalidDataException>(() => Icons.Register(Own));
    }

    [Fact]
    public void ReplacementMustBeNamed()
    {
        // Its own icon: other tests of this process look at the common ones.
        Icons.Register(Own.Replace("test-own", "test-first"));
        Assert.Throws<InvalidDataException>(() => Icons.Register(Own.Replace("test-own", "test-first")));
        Assert.Throws<InvalidDataException>(() => Icons.Register(Own.Replace("test-own", "settings")));
        Assert.Throws<InvalidDataException>(() => Icons.Register(Own.Replace("test-own", "test-second"), "test-first"));
        var mine = Icons.Register(Own.Replace("test-own", "test-first").Replace("Проба", "Своя"), "test-first");
        Assert.Same(mine[0], Icons.Get("test-first"));
        Assert.Equal("Своя", Icons.Get("test-first").Name);
    }

    [Theory]
    [InlineData("\"action\"", "\"other\"")]
    [InlineData("\"Проба\"", "\"\"")]
    [InlineData(", \"hero\": true", "")]
    [InlineData("[0, -0.5], [0.5, 0.5]] }", "[0, -0.5], [0.5, 0.5]], \"hero\": true }")]
    [InlineData("\"test-own\"", "\"Своя\"")]
    [InlineData("\"hero\": true", "\"hero\": true, \"corner\": true")]
    [InlineData("[0.5, 0.5]] }", "[0.5, 0.5]], \"corner\": true }")]
    public void MistakesAreFound(string right, string wrong) =>
        Assert.Throws<InvalidDataException>(() => Icons.Register(Own.Replace(right, wrong)));
}
