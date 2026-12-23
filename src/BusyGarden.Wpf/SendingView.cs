using System.Windows;
using System.Windows.Media;
using BusyGarden.Motion;
using BusyGarden.Motion.Data;

namespace BusyGarden.Wpf;

/// <summary>The flower of the program folds into an envelope and flies away with the message, by the table SD.</summary>
public sealed class SendingView : RayView
{
    private readonly record struct Pose(double Fold, double Fly);
    private static readonly Dictionary<string, Pose> Poses = new()
    {
        ["дома"] = new(0, 0), ["складывается"] = new(1, 0), ["летит"] = new(1, 1), ["вздрагивает"] = new(1, 0), ["улетел"] = new(1, 1), ["остался"] = new(1, 0),
    };
    private static readonly RayIcon Envelope = Icons.Get("write");
    private readonly PoseMotion<Pose> hero = new(MotionHeroes.Get("SD"), "дома", Poses,
        (a, b, p) => new(RaySignShape.Mix(a.Fold, b.Fold, p), RaySignShape.Mix(a.Fly, b.Fly, p)), RayMotion.Current);

    public void Send() => Go("U", "send.asked");
    public void Done() => Go("W", "send.done");
    public void Failed() => Go("W", "send.failed");
    public void Again() => Go("U", "form.again");

    private void Go(string cause, string name)
    {
        hero.Send(cause, name, Now);
        Refresh();
    }

    protected override void Reset() { }
    protected override void UpdateFrame(double now) { }
    protected override bool Moving(double now) => hero.Moving(now);

    protected override void OnRender(DrawingContext canvas)
    {
        base.OnRender(canvas);
        if (Flower is not { } flower) return;
        var now = Now;
        var pose = hero.At(now);
        if (pose.Fly >= 1) return;
        var (size, open) = (Diameter * .8, 1 - pose.Fold);
        var shake = hero.State == "вздрагивает" ? MotionEase.At("shake", hero.Progress(now)) * .07 : 0;
        var middle = new Point(ActualWidth / 2 + (shake + 1.6 * pose.Fly) * size, ActualHeight / 2 - 1.2 * pose.Fly * size);
        canvas.PushOpacity(1 - pose.Fly);
        if (Lantern.Of(flower) is { } lantern && lantern.Knows(Envelope))
            Lanterns.Draw(canvas, middle, size / 2, lantern.Icon(Envelope, open, LanternPose.Lit, size), LanternColors, 1, pose.Fold);
        else
            Painter.Draw(canvas, new Rect(middle.X - size / 2, middle.Y - size / 2, size, size), MenuIconMorph.Frame(flower, Envelope, open), Palette, ColorOf(InkBrush), thinnest: 1.5);
        canvas.Pop();
    }
}
