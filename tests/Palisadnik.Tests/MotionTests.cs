using System.Text.Json;
using Palisadnik.Motion;
using Palisadnik.Motion.Data;
using Xunit;

namespace Palisadnik.Tests;

public sealed class MotionTests
{
    [Theory]
    [InlineData("daisy-menu.json")]
    [InlineData("daisy-stagger.json")]
    public void ReferenceFrames(string file)
    {
        using var reference = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Reference", file)));
        foreach (var sample in reference.RootElement.EnumerateArray())
        {
            var progress = sample.GetProperty("Progress").GetDouble();
            var flower = Flower.Get("daisy");
            var frame = file == "daisy-menu.json" ? MenuIconMorph.Frame(flower, MenuIcon.Settings, progress)
                : SignMorph.Frame(RaySignShape.Of(flower, 48), MenuIconShape.Strokes(MenuIcon.Update), progress);
            var expected = sample.GetProperty("Rays").EnumerateArray().ToArray();
            Assert.Equal(expected.Length, frame.Length);
            for (var i = 0; i < frame.Length; i++)
            {
                var ray = frame[i];
                var e = expected[i];
                Assert.Equal(e.GetProperty("X").GetDouble(), ray.X, 9);
                Assert.Equal(e.GetProperty("Y").GetDouble(), ray.Y, 9);
                Assert.Equal(e.GetProperty("Angle").GetDouble(), ray.Angle, 9);
                Assert.Equal(e.GetProperty("Half").GetDouble(), ray.Half, 9);
                Assert.Equal(e.GetProperty("Width").GetDouble(), ray.Width, 9);
            }
        }
    }

    [Fact]
    public void AllFlowersKeepTheirRays()
    {
        foreach (var flower in Flower.All)
        {
            var home = RaySignShape.Of(flower, 48);
            foreach (var icon in Icons.All)
                for (var i = 0; i <= 20; i++)
                {
                    Check(MenuIconMorph.Frame(flower, icon, i / 20.0));
                    Check(HeaderBloom.Circle(flower, 48, i / 20.0, 1));
                    Check(SignMorph.Frame(home, RaySignShape.Icon(flower, 24, 48), i / 20.0));
                    foreach (var mode in Enum.GetValues<RayTurn>())
                    {
                        var frame = RayUnroll.At(flower, mode, i / 20.0, new(100, 100, 200, 300, 10, 200, 48, 2), 20, _ => 5);
                        Check([.. frame.Rays, frame.Stem]);
                    }
                }
        }
        static void Check(RayStroke[] rays)
        {
            Assert.Equal(49, rays.Length);
            Assert.Single(rays, r => r.Hero);
            Assert.All(rays, r => Assert.True(double.IsFinite(r.X + r.Y + r.Angle + r.Bend) && r.Half > 0 && r.Width > 0 && r.Opacity == 1));
        }
    }

    [Fact]
    public void PairsKeepEveryRayAndGoTheShortWay()
    {
        var iris = Flower.Get("iris");
        var home = RaySignShape.Of(iris, 48);
        var name = Letters.Current.Word("Ирис", (2, 1)).Rays(49).Select(ray => new RayStroke(ray)).ToArray();
        double Way(RayStroke[] to) => home.Zip(to).Where(p => !p.First.Hero)
            .Sum(p => Math.Pow(p.First.X - p.Second.X, 2) + Math.Pow(p.First.Y - p.Second.Y, 2));
        var ordered = RayPairs.Order(home, name);
        Assert.Equal(name.OrderBy(r => r.X).ThenBy(r => r.Y).ThenBy(r => r.Angle), ordered.OrderBy(r => r.X).ThenBy(r => r.Y).ThenBy(r => r.Angle));
        Assert.Equal(Array.FindIndex(home, r => r.Hero), Array.FindIndex(ordered, r => r.Hero));
        var rays = Enumerable.Range(0, 49).Where(i => !home[i].Hero).ToArray();
        for (var i = 0; i < rays.Length; i++)
            for (var k = i + 1; k < rays.Length; k++)
            {
                var swapped = ordered.ToArray();
                (swapped[rays[i]], swapped[rays[k]]) = (swapped[rays[k]], swapped[rays[i]]);
                Assert.True(Way(swapped) >= Way(ordered) - 1e-9);
            }
    }

    [Fact]
    public void BendReversesWithDirection()
    {
        RayStroke a = new(0, 0, 0, 1, 1, .2);
        RayStroke b = a with { Angle = Math.PI, Bend = -.2 };
        Assert.Equal(.2, RaySignShape.Blend(a, b, .5).Bend, 9);
    }

    [Fact]
    public void InterruptedMorphStartsAtCurrentFrame()
    {
        var policy = new RayMotion();
        var flower = Flower.All[0];
        var motion = new RaySignMotion(flower, 48, policy);
        motion.Set(MenuIconShape.Strokes(MenuIcon.Update), 0);
        var current = motion.Frame(.3);
        motion.Set(MenuIconShape.Strokes(MenuIcon.Settings), .3);
        Assert.Equal(current, motion.Frame(.3));
        policy.User = false;
        Assert.Equal(MenuIconShape.Strokes(MenuIcon.Settings), motion.Frame(.3));
    }

    [Fact]
    public void EveryLifeKeepsTheRulesOfTheFamily()
    {
        foreach (var flower in Flower.All)
        {
            var life = FlowerLife.Of(flower);
            var home = RaySignShape.Of(flower, 48);
            foreach (var icon in Icons.All)
            {
                var shape = MenuIconMorph.Frame(flower, icon, 0);
                Near(shape, life.Turn(shape, home, 0));
                Near(home, life.Turn(shape, home, 1));
                for (var p = 0.0; p <= 1; p += .1) Whole(life.Turn(shape, home, p));
            }
            Lives(life.IconSeconds, t => life.InIcon(flower, 48, t));
            Lives(life.SignSeconds, t => life.InSign(flower, 48, t));

            // What does not repeat comes to rest and asks for no more frames.
            var motion = new MenuHoverMotion(flower, MenuIcon.Settings, new RayMotion());
            motion.Hover(true, 0);
            Assert.Equal(life.Repeats, motion.Moving(1000));
            if (!life.Repeats) Near(home, motion.Frame(1000));

            void Lives(double seconds, Func<double, RayStroke[]> frame)
            {
                if (seconds <= 0) return;
                Near(home, frame(0));
                Near(home, frame(seconds));
                for (var i = 0; i <= 60; i++) Whole(frame(seconds * i / 60));
            }

            void Whole(RayStroke[] rays)
            {
                Assert.Equal(home.Length, rays.Length);
                Assert.Equal(Array.FindIndex(home, r => r.Hero), Array.FindIndex(rays, r => r.Hero));
                Assert.All(rays, r => Assert.True(double.IsFinite(r.X + r.Y + r.Angle + r.Half + r.Width + r.Bend) && Math.Abs(r.X) < 2 && Math.Abs(r.Y) < 2, $"{flower.Id}: {r}"));
            }
        }

        static void Near(RayStroke[] expected, RayStroke[] actual)
        {
            Assert.Equal(expected.Length, actual.Length);
            Assert.All(expected.Zip(actual), pair => Assert.True(Math.Abs(pair.First.X - pair.Second.X) + Math.Abs(pair.First.Y - pair.Second.Y) +
                Math.Abs(Math.Sin(pair.First.Angle - pair.Second.Angle)) + Math.Abs(pair.First.Half - pair.Second.Half) < 1e-6));
        }
    }

    [Fact]
    public void HeroTableHasNoDeadEnds()
    {
        const string good = """{"code":"XX","states":["дома","идёт"],"transitions":[{"id":"XX-1","from":"дома","to":"идёт","cause":"W","event":"x","timing":"flight"},{"id":"XX-2","from":"идёт","to":"дома","cause":"S","event":"motion.end","timing":null}]}""";
        Assert.Equal("XX", MotionHeroDefinition.Parse(good).Code);
        Assert.Throws<InvalidDataException>(() => MotionHeroDefinition.Parse(good.Replace("\"from\":\"идёт\"", "\"from\":\"дома\"")));
        Assert.Throws<InvalidDataException>(() => MotionHeroDefinition.Parse(good.Replace("\"flight\"", "\"нет\"")));
    }

    [Fact]
    public void DurationsComeFromData()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder != null && !File.Exists(Path.Combine(folder.FullName, "Palisadnik.sln")))
            folder = folder.Parent;
        Assert.NotNull(folder);
        var source = Path.Combine(folder.FullName, "src", "Palisadnik.Motion");
        foreach (var file in Directory.EnumerateFiles(source, "*.cs", SearchOption.TopDirectoryOnly))
        {
            var code = File.ReadAllText(file);
            Assert.DoesNotMatch(@"(?i)\b(?:duration|seconds|lifetimeMilliseconds|transition|lap|fade|morph|timing)\s*(?:=>|=)\s*\d+(?:\.\d+)?\s*;", code);
            foreach (System.Text.RegularExpressions.Match match in System.Text.RegularExpressions.Regex.Matches(code, "Timings\\.Get\\(\"([^\"]+)\"\\)"))
                Assert.True(Timings.All.ContainsKey(match.Groups[1].Value), match.Value);
        }
    }
}
