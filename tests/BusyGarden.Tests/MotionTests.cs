using System.Text.Json;
using BusyGarden.Motion;
using BusyGarden.Motion.Data;
using Xunit;

namespace BusyGarden.Tests;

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
                    Check(MenuIconMorph.Frame(flower, icon, i / 20.0, 48));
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
        var name = RaySignShape.Of(Flower.Get("daisy"), 48);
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
                var shape = MenuIconMorph.Frame(flower, icon, 0, 48);
                Near(shape, life.Turn(flower, shape, home, 0));
                Near(home, life.Turn(flower, shape, home, 1));
                for (var p = 0.0; p <= 1; p += .1) Whole(life.Turn(flower, shape, home, p));
            }
            Lives(Timings.Get("lap").Seconds, t => life.InIcon(flower, 48, t));
            for (var i = 0; i < life.SignTurns.Count; i++)
            {
                var (turn, petals) = (life.SignTurns[i], flower.Id == "daisy" && i == 0);
                Lives(Timings.Get(life.SignTiming(i)).Seconds, t =>
                {
                    var frame = turn(flower, 48, t);
                    // Only the petals the daisy drops are more than the flower has, and they are never quite solid.
                    Assert.True(petals || frame.Length == home.Length);
                    Assert.All(frame[home.Length..], ray => Assert.True(!ray.Hero && ray.Opacity is >= 0 and < 1 && ray.Half > 0 && Math.Abs(ray.X) < 2 && Math.Abs(ray.Y) < 2));
                    return i == 0 && t > 0 && t < Timings.Get(life.SignTiming(i)).Seconds ? frame[..home.Length] : frame;
                });
            }

            void Lives(double seconds, Func<double, RayStroke[]> frame)
            {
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

    // Flowers that have no life of their own yet. A flower that gets one leaves this list, a flower that loses it is a mistake.
    private static readonly string[] Calm = ["forget-me-not"];

    [Fact]
    public void CalmFlowersStandStill()
    {
        Assert.Equal(Calm, Flower.All.Where(flower => flower.Lantern == null && FlowerLife.Of(flower).SignTurns.Count == 0).Select(flower => flower.Id));
        foreach (var flower in Calm.Select(Flower.Get))
        {
            var home = RaySignShape.Of(flower, 48);
            var motion = new HeaderBloomMotion(flower, 48, new RayMotion());
            foreach (var over in new[] { true, false, true })
            {
                motion.Hover(over, 10);
                Assert.False(motion.Moving(10.1));
                Assert.Equal(home, motion.Frame(10.1));
            }
        }
    }

    [Fact]
    public void NextVisitStartsWithTheNextTurn()
    {
        // A lantern has its own, see LanternTests.
        foreach (var flower in Flower.All.Where(flower => flower.Lantern == null && !Calm.Contains(flower.Id)))
        {
            var turns = FlowerLife.Of(flower).SignTurns;
            var motion = new HeaderBloomMotion(flower, 48, new RayMotion());
            var now = 0.0;
            for (var visit = 0; visit <= turns.Count; visit++, now += 100)
            {
                motion.Hover(true, now);
                Assert.Equal(turns[visit % turns.Count](flower, 48, 1.2), motion.Frame(now + 1.2), new Close());
                motion.Hover(false, now + 1.6);
                Assert.Equal(RaySignShape.Of(flower, 48), motion.Frame(now + 50));
                Assert.False(motion.Moving(now + 50));
            }
        }
    }

    // The order and the times the author has chosen: petals, a bud, the tail goes round, the wind.
    [Fact]
    public void DaisyDropsPetalsAndGoesOnAfterItsOwnTime()
    {
        var daisy = Flower.Get("daisy");
        var turns = FlowerLife.Of(daisy).SignTurns;
        var motion = new HeaderBloomMotion(daisy, 48, new RayMotion());
        motion.Hover(true, 0);
        var starts = new[] { 0, 2, 6.8, 11.6, 16.4, 18.4 };
        for (var i = 0; i < starts.Length; i++)
            foreach (var t in new[] { .7, 1.3 })
                Assert.Equal(turns[i % 4](daisy, 48, t), motion.Frame(starts[i] + t), new Close());
        Assert.Equal(4, turns.Count);
        Assert.Equal(49 + 16, turns[0](daisy, 48, 1.2).Length); // Two petals of eight rays are in the air.
        Assert.All(turns.Skip(1), turn => Assert.Equal(49, turn(daisy, 48, 1.2).Length));

        // The mouse goes while they fall: they fade from where they are.
        var visit = new HeaderBloomMotion(daisy, 48, new RayMotion());
        visit.Hover(true, 0);
        var seen = visit.Frame(1);
        Assert.True(seen.Length > 49);
        visit.Hover(false, 1);
        Assert.Equal(seen, visit.Frame(1), new Close());
        Assert.All(visit.Frame(1.3)[49..].Zip(seen[49..]), pair => Assert.True(pair.First.Opacity < pair.Second.Opacity));
        Assert.Equal(RaySignShape.Of(daisy, 48), visit.Frame(2));

        // Any size of the flower has whole petals.
        foreach (var count in new[] { 24, 72 }) Assert.Equal(count + 1 + count / 3, turns[0](daisy, count, 1.2).Length);
    }

    // As in Steno: gathered, lived, came back, shook, waited, and from the start while the mouse is there.
    [Fact]
    public void IconGoesRoundUnderTheMouse()
    {
        double Long(string name) => Timings.Get(name).Seconds;
        var (hover, lap, shake) = (Long("hover"), Long("lap"), Long("shake"));
        var round = 2 * hover + lap + shake + Long("hover-rest");
        foreach (var flower in Flower.All)
        {
            var motion = new MenuHoverMotion(flower, MenuIcon.Settings, new RayMotion());
            var (rest, home) = (MenuIconMorph.Frame(flower, MenuIcon.Settings, 0), RaySignShape.Of(flower, flower.IconRays));
            Assert.False(motion.Moving(5));
            Assert.Equal(rest.ToHashSet(), motion.Frame(5).ToHashSet());
            motion.Hover(true, 10);
            foreach (var start in new[] { 10, 10 + round, 10 + 200 * round })
            {
                Assert.Equal(MenuIconMorph.Frame(flower, MenuIcon.Settings, .5), motion.Frame(start + hover / 2), new Close());
                Assert.Equal(FlowerLife.Of(flower).InIcon(flower, flower.IconRays, 1), motion.Frame(start + hover + 1), new Close());
                Assert.NotEqual(rest, motion.Frame(start + 2 * hover + lap + shake / 4));
                Assert.Equal(rest, motion.Frame(start + round - .1));
                Assert.True(motion.Moving(start + round - .1));
            }
            motion.Hover(false, 10 + 201 * round + hover + 1);
            Assert.Equal(rest, motion.Frame(10 + 201 * round + 2 * hover + 1.1));
            Assert.False(motion.Moving(10 + 201 * round + 2 * hover + 1.1));
            Assert.Equal(home.Length, rest.Length);
        }
    }

    private sealed class Close : IEqualityComparer<RayStroke>
    {
        public bool Equals(RayStroke a, RayStroke b) => Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y) + Math.Abs(a.Angle - b.Angle) + Math.Abs(a.Half - b.Half) + Math.Abs(a.Rainbow - b.Rainbow) < 1e-6;
        public int GetHashCode(RayStroke ray) => 0;
    }

    // A download begins and ends with the flower at rest, never jumps and has all the rays; a new flower without its own way is let through.
    [Fact]
    public void DownloadBeginsAndEndsWithTheFlower()
    {
        var own = 0;
        foreach (var flower in Flower.All)
        {
            var count = flower.RaysFor(96);
            RayStroke[]? At(double load, double share, double? time) => FlowerLife.Of(flower).Loading(flower, count, new(load, 1, share, LanternDownload.Ring) { Time = time });
            if (At(1, 0, 0) is null) continue;
            own++;
            var home = RaySignShape.Of(flower, count);
            foreach (var share in new[] { 0, .37, 1 })
                foreach (var (ray, rest) in At(0, share, 1.3)!.Zip(home))
                    Assert.True(Math.Abs(ray.X - rest.X) + Math.Abs(ray.Y - rest.Y) + Math.Abs(ray.Half - rest.Half) + Math.Abs(ray.Angle - rest.Angle) + Math.Abs(ray.Opacity - 1) + ray.Rainbow < 1e-6, flower.Id);
            Assert.All(At(1, 1, null)!, ray => Assert.Equal(1, ray.Opacity, 6)); // Everything is here: nothing is pale.
            Assert.Contains(At(1, .5, null)!, ray => ray.Opacity < .5);
            for (var i = 0; i < 500; i++)
            {
                var (a, b) = (At(1, i / 500.0, i * .02)!, At(1, (i + 1) / 500.0, (i + 1) * .02)!);
                Assert.Equal(home.Length, a.Length);
                Assert.All(a.Zip(b), pair => Assert.InRange(Math.Abs(pair.First.X - pair.Second.X) + Math.Abs(pair.First.Y - pair.Second.Y), 0, .06));
            }
        }
        Assert.Equal(4, own);
    }

    [Fact]
    public void DropsFallIntoTheEye()
    {
        LanternLoading Now(double? time, double load = 1) => new(load, 1, .5, LanternDownload.Ring) { Time = time };
        var lap = Timings.Get("lap").Seconds;
        Assert.Equal((EyePose.Calm, null), EyebrightLife.Drops(Now(null)));
        Assert.Equal(EyePose.Calm, EyebrightLife.Drops(Now(lap * .3, 0)).Pose);
        var moments = Enumerable.Range(0, 401).Select(i => EyebrightLife.Drops(Now(lap * i / 400))).ToArray();
        Assert.Contains(moments, moment => moment.Pose.Open < .05);
        Assert.Contains(moments, moment => moment.Drop is { Fallen: > .95, Size: > .95 });
        Assert.All(moments.Zip(moments.Skip(1)), pair => Assert.InRange(Math.Abs(pair.First.Pose.Open - pair.Second.Pose.Open) + Math.Abs(pair.First.Pose.Y - pair.Second.Pose.Y), 0, .12));
        Assert.All(moments, moment => Assert.InRange(moment.Pose.Open, 0, 1.001));
    }

    // The words in style/ and the tables the programs run by are one thing.
    [Fact]
    public void RulesSayWhatTheTablesDo()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(folder!.FullName, "BusyGarden.sln"))) folder = folder.Parent;
        var rows = File.ReadAllLines(Path.Combine(folder.FullName, "style", "motion.md")).Where(line => line.StartsWith("| ")).Select(line => line.Split('|').Select(cell => cell.Trim()).ToArray()).ToArray();
        foreach (var code in MotionHeroes.All)
        {
            var hero = MotionHeroes.Get(code);
            foreach (var row in hero.Transitions)
            {
                var words = Assert.Single(rows, cells => cells[1] == row.Id);
                Assert.EndsWith($"→ `{row.To}`", words[2]);
                Assert.StartsWith($"`{row.Cause} {row.Event}`", words[3]);
                Assert.Equal(row.Timing == null ? "–" : $"`{row.Timing}`", words[5]);
            }
            Assert.Equal(hero.Transitions.Select(row => row.Id).Distinct().Count(), rows.Count(cells => cells[1].StartsWith(code + "-")));
        }
    }

    // A tick of the hero opens into the straight heart of the flower and comes back the same.
    [Fact]
    public void CornerTurnsIntoALineAndBack()
    {
        RayStroke tick = new(0, 0, 0, 1, 1, Hero: true, Along: -.3, Across: .5), line = new(0, 0, Math.PI, 1, 1, Hero: true);
        var half = RaySignShape.Blend(tick, line, .5);
        Assert.Equal((-.15, .25), (half.Along, half.Across));
        Assert.Equal(line with { Along = 0, Across = 0 }, RaySignShape.Blend(tick, line, 1));
        // Turned over it is the same tick seen from the other end.
        var over = RaySignShape.Blend(tick, tick with { Angle = Math.PI, Along = .3, Across = -.5 }, .5);
        Assert.Equal((-.3, .5), (over.Along, over.Across));
    }

    // The mouse comes and goes at any moment; the drawing never jumps.
    [Theory]
    [InlineData(.15, .1)]
    [InlineData(.7, .2)]
    [InlineData(1.1, .4)]
    [InlineData(2.6, .3)]
    public void IrisTurnsBackFromAnyMoment(double stay, double away)
    {
        var iris = Flower.Get("iris");
        var menu = new MenuHoverMotion(iris, MenuIcon.Settings, new RayMotion());
        void Turn(bool on, double now) => menu.Hover(on, now);
        // Before the first visit the rays of the icon have no order yet.
        Turn(true, -20);
        Turn(false, -10);
        double[] moments = [0, stay, stay + away, stay + away + stay];
        for (var i = 0; i < moments.Length; i++)
        {
            var was = menu.Frame(moments[i]);
            Turn(i % 2 == 0, moments[i]);
            Assert.All(was.Zip(menu.Frame(moments[i])), pair => Assert.True(Math.Abs(pair.First.X - pair.Second.X) + Math.Abs(pair.First.Y - pair.Second.Y) + Math.Abs(pair.First.Half - pair.Second.Half) < 1e-6));
        }
        Assert.Equal(MenuIconMorph.Frame(iris, MenuIcon.Settings, 0), menu.Frame(100));
        Assert.False(menu.Moving(100));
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
    public void ProgramBringsItsOwnTimes()
    {
        const string table = """{"code":"XX","states":["дома","идёт"],"transitions":[{"id":"XX-1","from":"дома","to":"идёт","cause":"W","event":"x","timing":"plough"},{"id":"XX-2","from":"идёт","to":"дома","cause":"S","event":"motion.end","timing":"flight"}]}""";
        Assert.Throws<InvalidDataException>(() => MotionHeroDefinition.Parse(table));
        var hero = MotionHeroDefinition.Parse(table, ["plough"]);
        Assert.Equal("XX", Assert.Single(MotionHeroDefinition.ParseAll($"[{table}]", ["plough"])).Key);
        var policy = new RayMotion { User = true, System = true };
        var motion = new HeroMotion(hero, "дома", policy, name => name == "plough" ? 7 : throw new KeyNotFoundException(name));
        Assert.True(motion.Dispatch("W", "x", 10));
        Assert.Equal(("plough", 17), (motion.Timing, motion.LastEnd));
        Assert.Equal(1, motion.Advance(17));
        Assert.Equal(17 + Timings.Get("flight").Seconds, motion.LastEnd); // A common name is the common time.
        Assert.Throws<KeyNotFoundException>(() => new HeroMotion(hero, "дома", policy).Dispatch("W", "x", 0));
    }

    [Fact]
    public void ReconcilePutsAStateWithoutATransition()
    {
        const string table = """{"code":"XX","states":["дома","идёт"],"transitions":[{"id":"XX-1","from":"дома","to":"идёт","cause":"W","event":"x","timing":"flight"},{"id":"XX-2","from":"идёт","to":"дома","cause":"S","event":"motion.end","timing":null}]}""";
        var motion = new HeroMotion(MotionHeroDefinition.Parse(table), "дома", new RayMotion { User = true, System = true }) { Position = 3 };
        motion.Take(1, 5);
        motion.Reconcile("идёт", 8);
        Assert.Equal(("идёт", null, 8d, 0d, 3d), (motion.State, motion.TransitionId, motion.Entered, motion.Duration, motion.Position));
        motion.Reconcile("дома", 9, "flight");
        Assert.Equal(9 + Timings.Get("flight").Seconds, motion.LastEnd);
        Assert.Throws<ArgumentException>(() => motion.Reconcile("нет", 10));
        Assert.Throws<KeyNotFoundException>(() => motion.Reconcile("идёт", 10, "нет"));
        Assert.Equal(("дома", 9d), (motion.State, motion.Entered)); // What is wrong changes nothing.
    }

    [Fact]
    public void DurationsComeFromData()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder != null && !File.Exists(Path.Combine(folder.FullName, "BusyGarden.sln")))
            folder = folder.Parent;
        Assert.NotNull(folder);
        var source = Path.Combine(folder.FullName, "src", "BusyGarden.Motion");
        foreach (var file in Directory.EnumerateFiles(source, "*.cs", SearchOption.TopDirectoryOnly))
        {
            var code = File.ReadAllText(file);
            Assert.DoesNotMatch(@"(?i)\b(?:duration|seconds|lifetimeMilliseconds|transition|lap|fade|morph|timing)\s*(?:=>|=)\s*\d+(?:\.\d+)?\s*;", code);
            foreach (System.Text.RegularExpressions.Match match in System.Text.RegularExpressions.Regex.Matches(code, "Timings\\.Get\\(\"([^\"]+)\"\\)"))
                Assert.True(Timings.All.ContainsKey(match.Groups[1].Value), match.Value);
        }
    }
}
