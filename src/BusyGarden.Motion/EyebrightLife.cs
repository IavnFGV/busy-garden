using BusyGarden.Motion.Data;

namespace BusyGarden.Motion;

/// <summary>The eyebright looks to the sides and blinks. In the header it looks around first, then dozes off and wakes with a start. The keys are in its file, in eye.</summary>
public sealed class EyebrightLife : FlowerLife
{
    /// <summary>In an icon, t from 0 to 1 of "lap".</summary>
    public static EyePose Glance(Flower flower, double t) => Key(flower.Eye!.Glance, t);

    /// <summary>One of its turns in the header, t from 0 to 1 of "header-life".</summary>
    public static EyePose Turn(Flower flower, int turn, double t) => Key(flower.Eye!.Turns[turn % flower.Eye.Turns.Length], t);

    /// <summary>
    /// A download is drops for the eyes, once in "lap": it looks up, a drop swells and falls into it, it blinks and is glad. The petals are colored meanwhile.
    /// </summary>
    /// <returns>The drop: how far it has fallen, from 0 above the flower to 1 in the eye, and how large it is. Null when there is none.</returns>
    public static (EyePose Pose, (double Fallen, double Size)? Drop) Drops(LanternLoading loading)
    {
        if (loading.Time is not { } time) return (EyePose.Calm, null);
        var t = time % Timings.Get("lap").Seconds / Timings.Get("lap").Seconds;
        const double swell = .1, fall = .38, hit = .56, shut = .62, open = .74;
        double Part(double from, double to) => RaySignShape.Smooth((t - from) / (to - from));
        var up = Part(0, .2) - Part(hit, shut);
        var lid = 1 - Part(hit - .02, shut) + Part(shut + .02, open);
        // Twice, and the second time not to the end.
        lid -= .45 * (Part(open, open + .06) - Part(open + .06, open + .14));
        var pose = EyePose.Mix(EyePose.Calm, new(lid, 0, -up), loading.Load);
        if (t < swell || t >= hit) return (pose, null);
        var fell = Math.Clamp((t - fall) / (hit - fall), 0, 1);
        return (pose, (fell * fell, Part(swell, fall) * loading.Load));
    }

    // Rays are only for the places that know nothing of the lid: there the eye gets smaller instead of closing.
    public override RayStroke[] InIcon(Flower flower, int count, double seconds) => Rays(flower, count, Glance(flower, seconds / Timings.Get("lap").Seconds));

    public override IReadOnlyList<SignTurn> SignTurns { get; } =
    [
        (flower, count, seconds) => Rays(flower, count, Turn(flower, 0, seconds / Timings.Get("header-life").Seconds)),
        (flower, count, seconds) => Rays(flower, count, Turn(flower, 1, seconds / Timings.Get("header-life").Seconds)),
    ];

    private static RayStroke[] Rays(Flower flower, int count, EyePose pose)
    {
        var (rays, eye) = (RaySignShape.Of(flower, count), Eye.Of(flower)!.Rest(pose));
        for (var i = 0; i < rays.Length; i++)
        {
            if (!rays[i].Hero && rays[i].Part != RayPart.Stem) continue;
            var to = rays[i].Hero ? eye.Spot : eye.Pupil;
            rays[i] = rays[i] with { X = to.X, Y = to.Y, Width = Math.Max(.01, rays[i].Width * Math.Clamp(pose.Open, 0, 1)) };
        }
        return rays;
    }

    private static EyePose Key(double[][] keys, double t)
    {
        var i = 0;
        while (i < keys.Length - 2 && t > keys[i + 1][0]) i++;
        var (a, b) = (keys[i], keys[i + 1]);
        return EyePose.Mix(new(a[1], a[2], a[3]), new(b[1], b[2], b[3]), RaySignShape.Smooth((t - a[0]) / (b[0] - a[0])));
    }
}
