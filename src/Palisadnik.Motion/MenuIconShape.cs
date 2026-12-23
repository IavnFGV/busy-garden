using Palisadnik.Motion.Data;

namespace Palisadnik.Motion;

/// <summary>Short names of common icons. Everything that takes an icon takes these too; the rest is found by Icons.Get.</summary>
public enum MenuIcon { Settings, Update, Write, OpenFile, Rename, Delete, Close, More, Look, Back }

public static class MenuIconShape
{
    public const int BodyCount = RayIcon.BodyCount;

    public static RayStroke[] Strokes(RayIcon icon, int count = BodyCount) => icon.Strokes(count).Select(ray => new RayStroke(ray)).ToArray();
}
