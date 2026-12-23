using BusyGarden.Motion;
using BusyGarden.Motion.Data;
using Xunit;

namespace BusyGarden.Tests;

public sealed class LanternTests
{
    private static readonly Lantern Physalis = Lantern.Of(Flower.Get("physalis"))!;
    private static double Seconds(string timing) => Timings.Get(timing).Seconds;

    private static void Whole(LanternPicture picture)
    {
        Assert.NotEmpty(picture.Lines);
        foreach (var line in picture.Lines)
        {
            Assert.All(line.Points, p => Assert.True(Math.Abs(p.X) < 2 && Math.Abs(p.Y) < 2, $"{p}"));
            Assert.All(line.Lit, lit => Assert.InRange(lit, 0, 1));
            Assert.All(line.Widths, width => Assert.True(width > 0));
            Assert.Equal(0, (line.Points.Length - 1) % line.Step);
            Assert.Equal((line.Points.Length - 1) / line.Step, line.Lit.Length);
        }
        Assert.All(picture.Gold.Paths.SelectMany(path => path), p => Assert.True(double.IsFinite(p.X + p.Y)));
    }

    [Fact]
    public void EveryStateIsDrawnWholeAtEverySize()
    {
        foreach (var size in new[] { 16, 24, 34, 60, 130 })
        {
            var state = new LanternState(true, new());
            state.Work(false, 0);
            state.Work(true, 1.1); // In the middle of the hops.
            for (var t = 0.0; t < 6; t += .05)
            {
                if (Math.Abs(t - 4) < .01) state.Work(false, t);
                Whole(Physalis.Draw(state.At(t).Pose, size));
            }
        }
    }

    // The user may change their mind at any moment.
    [Fact]
    public void TurningBackStartsFromWhatIsSeen()
    {
        for (var at = .05; at < 3; at += .05)
        {
            var state = new LanternState(true, new());
            state.Work(false, 0);
            var seen = state.At(at).Pose;
            state.Work(true, at);
            var next = state.At(at).Pose;
            Assert.Equal(seen.Berry, next.Berry, 6);
            Assert.Equal(seen.Light, next.Light, 6);
            Assert.Equal(seen.Open, next.Open, 6);
            Assert.Equal(seen.Aside, next.Aside, 6);
        }
    }

    [Fact]
    public void BerryBurnsWhileItFallsAndGoesOutOnTheGround()
    {
        var state = new LanternState(true, new());
        state.Work(false, 0);
        var ground = Seconds("husk") + Seconds("drop");
        Assert.InRange(state.At(ground - .001).Pose.Light, .85, 1);
        Assert.Equal(1, state.At(ground).Pose.Berry, 3);
        var end = ground + Seconds("glass") + Seconds("settle");
        Assert.True(state.Moving(end - .01));
        Assert.False(state.Moving(end + .01));
        Assert.Equal(LanternPose.Out, state.At(end + .01).Pose);
        state.Failed(end + 1);
        Assert.Equal(LanternPose.Out, state.At(end + 5).Pose);
        state.Work(true, end + 6);
        Assert.Equal(LanternPose.Lit, state.At(end + 20).Pose);
    }

    [Fact]
    public void WithoutAnimationEverythingIsThereAtOnce()
    {
        var policy = new RayMotion { User = false };
        var state = new LanternState(true, policy);
        state.Work(false, 0);
        Assert.Equal((LanternPose.Out, false), (state.At(0).Pose, state.Moving(0)));
        state.Work(true, 1);
        Assert.Equal(LanternPose.Lit, state.At(1).Pose);
        var header = new LanternHeader(state, policy);
        header.PageChosen(2);
        Assert.Equal(LanternPose.Lit, header.At(2).Pose);
        var update = new LanternUpdate(policy);
        update.Check(3);
        Assert.False(update.Moving(3));
        update.Answer(true, 3);
        update.Download(3);
        update.Share(.4, 3);
        var loading = update.At(3).Loading!.Value;
        Assert.Equal((1, .4, null, 1), (loading.Load, loading.Share, loading.Drop, loading.Swap));
        Assert.False(update.Moving(30));
        update.Done(31);
        Assert.Null(update.At(31).Loading);
    }

    // Ribs are alike: after a turn by one the drawing is the same.
    [Fact]
    public void TurnByOneRibEndsWhereItBegan()
    {
        var home = Physalis.Draw(LanternPose.Lit, 34);
        var end = Physalis.Draw(LanternPose.Lit with { Spin = 1 - 1e-9 }, 34);
        foreach (var line in home.Lines)
            Assert.Contains(end.Lines, other => other.Soft > .99 && other.Points.Length == line.Points.Length && other.Points.Zip(line.Points).All(p => Math.Abs(p.First.X - p.Second.X) + Math.Abs(p.First.Y - p.Second.Y) < .01));
    }

    [Fact]
    public void EveryKnownIconOpensAndComesBack()
    {
        var known = Icons.All.Where(Physalis.Knows).ToArray();
        Assert.Equal(["about", "power", "settings", "update", "view", "write"], known.Select(icon => icon.Id).Order());
        foreach (var icon in known)
        {
            Assert.Contains(icon.Id, Flower.Get("physalis").Lantern!.Icons.Keys);
            for (var i = 0; i <= 20; i++) Whole(Physalis.Icon(icon, i / 20.0, LanternPose.Lit, 24));
            var motion = new LanternIcon(Physalis, icon, new());
            Assert.Equal(0, motion.At(0, 24).Share);
            motion.Hover(true, 0);
            Assert.Equal(1, motion.At(Seconds("hover") + .1, 24).Share);
            var shaken = Seconds("hover") * 2 + Seconds("lap");
            Assert.Equal(0, motion.At(shaken + .1, 24).Share);
            Assert.NotEqual(0, motion.At(shaken + .1, 24).Turn);
            motion.Hover(false, shaken + .1);
            Assert.False(motion.Moving(shaken + 5));
        }
    }

    [Fact]
    public void LanternDoesItsThreeThingsInTurn()
    {
        var hover = new LanternHover(new());
        var time = 0.0;
        foreach (var turn in new[] { LanternTurn.Sway, LanternTurn.Glow, LanternTurn.Peek, LanternTurn.Sway })
        {
            hover.Hover(true, time);
            Assert.Equal(turn, hover.At(LanternPose.Lit, time + 1).Turn);
            Assert.Equal(0, hover.At(LanternPose.Lit, time).Strength, 6);
            hover.Hover(false, time + 1);
            Assert.Equal(LanternPose.Lit, hover.At(LanternPose.Lit, time + 50));
            Assert.False(hover.Moving(time + 50));
            time += 100;
        }
    }

    [Fact]
    public void DownloadShowsBothDrawingsInTurn()
    {
        var update = new LanternUpdate(new());
        var first = new List<LanternDownload>();
        for (var visit = 0; visit < 2; visit++)
        {
            var now = visit * 100.0;
            update.Check(now);
            update.Answer(true, now + 1);
            update.Download(now + 2);
            var kinds = new List<LanternDownload>();
            for (var t = now + 2; t < now + 20; t += .05)
            {
                update.Share((t - now - 2) / 18, t);
                var scene = update.At(t);
                if (scene.Loading is not { } loading) continue;
                Whole(Physalis.Download(loading, 130));
                if (kinds.Count == 0 || kinds[^1] != loading.Kind) kinds.Add(loading.Kind);
            }
            Assert.True(kinds.Count >= 3);
            Assert.All(kinds.Zip(kinds.Skip(1)), pair => Assert.NotEqual(pair.First, pair.Second));
            first.Add(kinds[0]);
            update.Done(now + 20);
            Assert.Null(update.At(now + 30).Loading);
            Assert.Equal("готово", update.State);
            update.Restarted(now + 31);
        }
        Assert.NotEqual(first[0], first[1]);
    }

    [Fact]
    public void RingHasAsMuchGoldAsIsDownloaded()
    {
        static double Long(LanternPicture picture) => picture.Gold.Paths[0].Zip(picture.Gold.Paths[0].Skip(1)).Sum(p => Math.Sqrt(Math.Pow(p.First.X - p.Second.X, 2) + Math.Pow(p.First.Y - p.Second.Y, 2)));
        LanternPicture At(double share) => Physalis.Download(new(1, 1, share, LanternDownload.Ring), 130);
        Assert.Equal(.5, Long(At(.5)) / Long(At(1)), 3);
        Assert.Equal(.25, Long(At(.25)) / Long(At(1)), 3);
    }
}
