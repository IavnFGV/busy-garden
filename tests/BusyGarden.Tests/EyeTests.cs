using System.Text.Json;
using BusyGarden.Motion;
using BusyGarden.Motion.Data;
using Xunit;

namespace BusyGarden.Tests;

public sealed class EyeTests
{
    private static readonly Flower Eyebright = Flower.Get("eyebright");
    private static readonly Eye Drawn = Eye.Of(Eyebright)!;
    private static double Seconds(string timing) => Timings.Get(timing).Seconds;
    private static double Far((double X, double Y) a, (double X, double Y) b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    private static void Near(EyePose a, EyePose b, double by = 1e-6) =>
        Assert.True(Math.Abs(a.Open - b.Open) + Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y) < by, $"{a} и {b}");

    private static void Whole(EyePicture picture)
    {
        Assert.All(picture.Lines.Append(picture.Lid).Concat(picture.Gold.Line is { } line ? [line] : []), line =>
        {
            Assert.True(line.Width > 0 && line.Points.Length > 1);
            Assert.All(line.Points, p => Assert.True(Math.Abs(p.X) < 1.35 && Math.Abs(p.Y) < 1.35, $"{p}"));
        });
        Assert.True(double.IsFinite(picture.Pupil.X + picture.Pupil.Y) && picture.Pupil.Radius >= 0);
        Assert.True(picture.Gold.Line != null || picture.Gold.Spot.Radius > picture.Gold.Hole.Radius);
        Assert.InRange(picture.Dark, 0, 1);
    }

    // rays.js draws the same frames, or the pages and the programs show different flowers.
    [Fact]
    public void PagesDrawTheSameEye()
    {
        using var file = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Reference", "eye-frames.json")));
        foreach (var frame in file.RootElement.EnumerateArray())
        {
            double Of(string name) => frame.GetProperty(name).GetDouble();
            var pose = new EyePose(Of("open"), Of("x"), Of("y"));
            var name = frame.TryGetProperty("icon", out var id) ? id.GetString()! : null;
            var picture = name == null ? Drawn.Draw(pose, Of("size")) : Drawn.Icon(Icons.Get(name), Of("p"), pose, Of("size"));
            var got = Pack(picture).ToArray();
            var want = frame.GetProperty("values").EnumerateArray().Select(value => value.GetDouble()).ToArray();
            Assert.Equal(want.Length, got.Length);
            for (var i = 0; i < want.Length; i++) Assert.True(Math.Abs(want[i] - got[i]) < 1e-6, $"{name ?? "цветок"}, {Of("size")}, {i}: {want[i]} и {got[i]}");
        }

        static IEnumerable<double> Pack(EyePicture p)
        {
            static double[] Disc(EyeDisc disc) => [disc.X, disc.Y, disc.Radius];
            static double[] Line(EyeLine line) => [.. new[] { line.Points[0], line.Points[line.Points.Length / 2], line.Points[^1] }.SelectMany(q => new[] { q.X, q.Y }), line.Points.Length, line.Width];
            return [.. p.Lines.Append(p.Lid).Concat(p.Gold.Line is { } gold ? [gold] : []).SelectMany(Line), .. p.Gold.Line == null ? [.. Disc(p.Gold.Spot), .. Disc(p.Gold.Hole)] : Array.Empty<double>(),
                .. Disc(p.Pupil), p.Dark, p.Share, p.Reach, .. p.Veil.SelectMany(q => new[] { q.X, q.Y })];
        }
    }

    // The numbers of the approved mockup.
    [Fact]
    public void EyeIsTheApprovedOne()
    {
        var calm = Drawn.Draw(EyePose.Calm, 72);
        Assert.Equal((0, -.125), (calm.Gold.Spot.X, calm.Gold.Spot.Y));
        Assert.Equal(23 / 80.0, calm.Gold.Spot.Radius, 9);
        Assert.Equal(10 / 80.0, calm.Pupil.Radius, 9);
        Assert.Equal(-.125 - 22 / 80.0, calm.Lid.Points[8].Y, 9);
        Assert.Equal(.62, Drawn.Drowsy.Open);
        // It goes down as an arc: still higher in the middle than at the ends.
        var doze = Drawn.Draw(Drawn.Drowsy, 72).Lid.Points;
        Assert.True(doze[8].Y < doze[0].Y - .05);
    }

    // Up to 20 points the lid dozes lower, open and closed stay the same, and it never jumps on the way.
    [Theory]
    [InlineData(16)]
    [InlineData(20)]
    public void SmallEyeDozesLower(int size)
    {
        double Lid(double open) { var eye = Drawn.Draw(new(open), size); return (eye.Lid.Points[8].Y - eye.Gold.Spot.Y) / eye.Gold.Spot.Radius; }
        var small = Eyebright with { Eye = Eyebright.Eye! with { Sizes = [.. Eyebright.Eye.Sizes.Select(own => own with { Drowsy = null })] } };
        foreach (var open in new[] { 0.0, 1 }) Assert.Equal(Eye.Of(small)!.Draw(new(open), size).Lid.Points, Drawn.Draw(new(open), size).Lid.Points);
        Assert.True(Lid(Drawn.Drowsy.Open) > (Eye.Of(small)!.Draw(Drawn.Drowsy, size) is var common ? (common.Lid.Points[8].Y - common.Gold.Spot.Y) / common.Gold.Spot.Radius : 0) + .1);
        for (var i = 0; i < 100; i++) Assert.InRange(Lid(i / 100.0) - Lid((i + 1) / 100.0), 0, .1);
        Assert.NotEqual(Drawn.Draw(EyePose.Calm, 20).Lines.Count, Drawn.Draw(EyePose.Calm, 24).Lines.Count);
    }

    [Fact]
    public void EyeIsSeenOnlyBelowTheLid()
    {
        foreach (var size in new[] { 16, 24, 72, 180 })
            foreach (var open in new[] { 0, .3, .62, 1 })
            {
                var picture = Drawn.Draw(new(open), size);
                Assert.Equal(picture.Lid.Points, picture.Veil[1..^3]);
                // Closed, the lid passes under the whole eye.
                if (open == 0) Assert.True(picture.Lid.Points[8].Y > picture.Gold.Spot.Y + picture.Gold.Spot.Radius);
            }
        // Nothing of an icon is cut.
        foreach (var icon in Icons.All)
            Assert.True(Drawn.Icon(icon, 0, EyePose.Calm, 36).Veil[..^2].All(p => p.Y < -1.35));
    }

    [Fact]
    public void EveryIconOpensAndIsItselfAtRest()
    {
        Assert.DoesNotContain(Eyebright.Eye!.Icons, icon => icon.Value.Proposal); // The author has approved every place.
        Assert.All(["look", "settings", "update", "view", "write"], id => Assert.Contains(id, Eyebright.Eye.Icons.Keys));
        Assert.All(Eyebright.Eye.Icons.Keys, id => Icons.Get(id));
        var end = Drawn.Draw(EyePose.Calm, 72);
        foreach (var icon in Icons.All.Where(icon => !icon.Id.StartsWith("test-")))
        {
            for (var i = 0; i <= 20; i++) Whole(Drawn.Icon(icon, i / 20.0, EyePose.Calm, 24));
            var open = Drawn.Icon(icon, 1, EyePose.Calm, 72);
            Same(end.Lines.Single().Points, open.Lines.Single().Points);
            Same(end.Lid.Points, open.Lid.Points);
            Same([(end.Pupil.X, end.Pupil.Y), (end.Pupil.Radius, 1)], [(open.Pupil.X, open.Pupil.Y), (open.Pupil.Radius, open.Dark)]);
            if (icon.Id == "view") continue; // The author has drawn it anew.
            // All lines of the icon are there, and only they.
            var picture = Drawn.Icon(icon, 0, EyePose.Calm, 36);
            var ring = picture.Gold.Line == null ? picture.Gold.Spot with { Radius = (picture.Gold.Spot.Radius + picture.Gold.Hole.Radius) / 2 } : default;
            var seen = picture.Lines.Append(picture.Lid).Concat(picture.Gold.Line is { } line ? [line] : []).SelectMany(l => l.Points.Zip(l.Points.Skip(1)))
                .Concat(Enumerable.Range(0, ring.Radius > 0 ? 64 : 0).Select(i => (On(ring, i), On(ring, i + 1)))).ToArray();
            foreach (var ray in icon.Strokes(216))
            {
                (double X, double Y) at = (ray.X, ray.Y);
                if (ray.Across != 0) at = (ray.X - Math.Sin(ray.Angle) * ray.Across, ray.Y + Math.Cos(ray.Angle) * ray.Across);
                var inside = ring.Radius > 0 && Far(at, (ring.X, ring.Y)) < ring.Radius;
                Assert.True(inside || seen.Any(piece => Beside(at, piece.Item1, piece.Item2) < .02), $"{icon.Id}: пропало {at}");
            }
        }

        static void Same((double X, double Y)[] a, (double X, double Y)[] b)
        {
            Assert.Equal(a.Length, b.Length);
            Assert.All(a.Zip(b), pair => Assert.True(Far(pair.First, pair.Second) < 1e-9));
        }
        static (double X, double Y) On(EyeDisc disc, int i) => (disc.X + disc.Radius * Math.Cos(Math.Tau * i / 64), disc.Y + disc.Radius * Math.Sin(Math.Tau * i / 64));
        static double Beside((double X, double Y) p, (double X, double Y) a, (double X, double Y) b)
        {
            var far = Far(a, b);
            var t = far > 0 ? Math.Clamp(((p.X - a.X) * (b.X - a.X) + (p.Y - a.Y) * (b.Y - a.Y)) / far / far, 0, 1) : 0;
            return Far(p, (a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t));
        }
    }

    // A program may draw its own icons and says nothing of the lid.
    [Fact]
    public void UnknownIconHasPlacesForBothHeroes()
    {
        var own = Assert.Single(Icons.Register("""[{ "id": "test-eye", "class": "action", "name": "Проба", "lines": [ { "points": [[-0.5, 0.5], [0, -0.5], [0.5, 0.5]] }, { "points": [[-0.2, 0.2], [0.2, 0.2]], "hero": true }] }]"""));
        Assert.False(Drawn.Knows(own));
        for (var i = 0; i <= 10; i++) Whole(Drawn.Icon(own, i / 10.0, EyePose.Calm, 24));
    }

    [Fact]
    public void IconGoesRoundAndTurnsBackFromWhatIsSeen()
    {
        var motion = new EyeIcon(Eyebright, MenuIcon.Settings, new());
        Assert.Equal(0, motion.At(0, 36).Picture.Share);
        Assert.False(motion.Moving(0));
        motion.Hover(true, 0);
        var (hover, lap) = (Seconds("hover"), Seconds("lap"));
        var looks = motion.At(hover + lap * .2, 36).Picture;
        Assert.Equal(1, looks.Share);
        Assert.True(looks.Pupil.X < -.1);
        Assert.Equal(0, motion.At(2 * hover + lap + .1, 36).Picture.Share);
        Assert.NotEqual(0, motion.At(2 * hover + lap + .1, 36).Turn);
        // In the middle of a blink, and of a shake in the next round.
        var round = 2 * hover + lap + Seconds("shake") + Seconds("hover-rest");
        foreach (var (at, on) in new[] { (round + hover + lap * .84, false), (round + hover + lap * .84 + .2, true), (3 * round + 2 * hover + lap + .1, false) })
        {
            var (was, turn) = motion.At(at, 36);
            motion.Hover(on, at);
            var (now, after) = motion.At(at, 36);
            Assert.Equal(was.Share, now.Share, 6);
            Assert.Equal(turn, after, 6);
            Assert.All(was.Lid.Points.Zip(now.Lid.Points), pair => Assert.True(Far(pair.First, pair.Second) < 1e-6));
        }
        Assert.Equal((0, 0), (motion.At(100, 36).Picture.Share, motion.At(100, 36).Turn));
        Assert.False(motion.Moving(100));

        var close = new EyeIcon(Eyebright, MenuIcon.Close, new());
        close.Hover(true, 0);
        Assert.False(close.Moving(.1));
    }

    [Fact]
    public void HeaderDoesItsTwoThingsInTurnAndReturnsToWork()
    {
        var (hover, life) = (new EyeHover(Eyebright, new()), Seconds("header-life"));
        var work = new EyePose(1, .6, .8);
        for (var visit = 0; visit < 3; visit++)
        {
            var start = visit * 100.0;
            hover.Hover(true, work, start);
            Near(work, hover.At(work, start));
            Near(EyebrightLife.Turn(Eyebright, visit, .5), hover.At(work, start + life / 2));
            Near(EyebrightLife.Turn(Eyebright, visit + 1, .5), hover.At(work, start + life * 1.5));
            var seen = hover.At(work, start + life * 1.5);
            hover.Hover(false, work, start + life * 1.5);
            Near(seen, hover.At(work, start + life * 1.5));
            Assert.Equal(work, hover.At(work, start + 50));
            Assert.False(hover.Moving(start + 50));
            hover.Hover(true, work, start + 60);
            hover.Hover(false, work, start + 61);
        }
        // The first from the calm flower is the life itself from its first moment.
        var calm = new EyeHover(Eyebright, new());
        calm.Hover(true, EyePose.Calm, 0);
        Near(EyebrightLife.Turn(Eyebright, 0, .05), calm.At(EyePose.Calm, life * .05));
    }

    private static readonly Dictionary<string, (double, double)> Places = new() { ["a"] = (-30, 40), ["b"] = (0, 7), ["c"] = (5, 0) };

    [Fact]
    public void EyeLooksAtTheOneWhoWaits()
    {
        var state = new EyeState(Eyebright, new(), id => Places[id]);
        var changed = 0;
        state.Changed += () => changed++;
        Assert.Equal(("дремлет", Drawn.Drowsy, false), (state.State, state.At(5), state.Moving(5)));

        state.Waits("a", 10); // OC-1
        Near(Drawn.Drowsy, state.At(10));
        Assert.True(state.Moving(10.1));
        Assert.Equal(("смотрит", "a", new EyePose(1, -.6, .8)), (state.State, state.Seen, state.At(10 + Seconds("hover"))));
        Assert.False(state.Moving(20));

        state.Waits("b", 20); // OC-2
        Assert.Equal("моргает", state.State);
        Near(new(0, 0, 1), state.At(20 + Seconds("shake") * .4));
        Assert.Equal(new EyePose(1, 0, 1), state.At(20.001 + Seconds("shake"))); // OC-3
        Assert.Equal("смотрит", state.State);

        state.Waits("c", 30);
        state.Waits("c", 30.1);
        Assert.Equal(["a", "b", "c"], state.Waiting);
        state.Answered("c", 40); // OC-4: the one that has waited longest.
        Assert.Equal(("смотрит", "a", new EyePose(1, -.6, .8)), (state.State, state.Seen, state.At(41)));

        state.Answered("a", 50);
        state.Answered("b", 60); // OC-5
        Assert.Equal(("дремлет", null), (state.State, state.Seen));
        Assert.True(state.Moving(60 + Seconds("settle") - .01));
        Assert.Equal((Drawn.Drowsy, false), (state.At(60 + Seconds("settle")), state.Moving(61)));
        Assert.Equal(6, changed);
        state.Answered("nobody", 70);
        Assert.Equal(6, changed);
    }

    // Everything may happen in the middle of a blink, and nothing jumps.
    [Fact]
    public void EventsInTheMiddleStartFromWhatIsSeen()
    {
        for (var at = .02; at < .8; at += .03)
            foreach (var what in new[] { "waits", "answered", "all" })
            {
                var state = new EyeState(Eyebright, new(), id => Places[id], ["a"]);
                Assert.Equal(new EyePose(1, -.6, .8), state.At(0));
                state.Waits("b", 0);
                var seen = state.At(at);
                if (what == "waits") state.Waits("c", at);
                else state.Answered("a", at);
                Near(seen, state.At(at));
                if (what == "all") state.Answered("b", at);
                Near(seen, state.At(at));
                Assert.Equal(what switch { "waits" => "c", "answered" => "b", _ => null }, state.Seen);
                Assert.Equal(what == "all" ? Drawn.Drowsy.Open : 1, state.At(at + 5).Open);
            }
    }

    [Fact]
    public void WithoutAnimationEverythingIsThereAtOnce()
    {
        var policy = new RayMotion { User = false };
        var state = new EyeState(Eyebright, policy, id => Places[id]);
        state.Waits("a", 0);
        Assert.Equal((new EyePose(1, -.6, .8), false), (state.At(0), state.Moving(0)));
        state.Waits("b", 1);
        Assert.Equal(("смотрит", new EyePose(1, 0, 1)), (state.State, state.At(1)));
        state.Answered("a", 2);
        state.Answered("b", 2);
        Assert.Equal(Drawn.Drowsy, state.At(2));

        var icon = new EyeIcon(Eyebright, MenuIcon.Look, policy);
        icon.Hover(true, 3);
        Assert.Equal((0, 0, false), (icon.At(3.3, 36).Picture.Share, icon.At(3.3, 36).Turn, icon.Moving(3.3)));
        var header = new EyeHover(Eyebright, policy);
        header.Hover(true, Drawn.Drowsy, 3);
        Assert.Equal((Drawn.Drowsy, false), (header.At(Drawn.Drowsy, 4), header.Moving(4)));

        // Switched off in the middle of a way.
        policy.User = true;
        state.Waits("a", 10);
        state.Waits("b", 11);
        policy.User = false;
        Assert.Equal((new EyePose(1, 0, 1), "смотрит"), (state.At(11.1), state.State));
        // Without places, as near the clock, it looks straight ahead.
        Assert.Equal(EyePose.Calm, new EyeState(Eyebright, policy, null, ["a"]).At(0));
    }

    [Theory]
    [InlineData("\"drowsy\": 0.62", "\"drowsy\": 2", "drowsy")]
    [InlineData("\"drawing\": \"veins\"", "\"drawing\": \"rim\"", "eye.sizes")]
    [InlineData("\"ring\": [0, 0, 0.44]", "\"ring\": [0, 0]", "eye.icons.view")]
    [InlineData("\"glance\": [[0, 1, 0, 0]", "\"glance\": [[0, 0.5, 0, 0]", "движение")]
    public void MistakesInAFileAreNamed(string right, string wrong, string what)
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(folder!.FullName, "BusyGarden.sln"))) folder = folder.Parent;
        var json = File.ReadAllText(Path.Combine(folder.FullName, "data", "flowers", "eyebright.json"));
        Assert.Contains(right, json);
        Assert.Contains(what, Assert.Throws<InvalidDataException>(() => Flower.Parse("flowers/eyebright.json", json.Replace(right, wrong))).Message);
    }
}
