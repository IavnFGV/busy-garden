namespace Palisadnik.Motion;

public enum RayRole
{
    Morph,

    Wave,

    Flower,
}

public enum RayLoad { Fine, NoFlowers, NoWaves }

public sealed class RayMotion
{
    private bool user = true, system = true;
    private RayLoad load;

    public static RayMotion Current { get; } = new();

    public event Action? Changed;

    public bool User { get => user; set => Set(ref user, value); }

    public bool System { get => system; set => Set(ref system, value); }

    public RayLoad Load { get => load; set => Set(ref load, value); }

    public bool Allows(RayRole role) => user && system && role switch
    {
        RayRole.Flower => load == RayLoad.Fine,
        RayRole.Wave => load != RayLoad.NoWaves,
        _ => true,
    };

    public string? Reason => !user ? "Анимация выключена в настройках."
        : !system ? "Анимация выключена в системе."
        : load switch
        {
            RayLoad.NoFlowers => "Компьютер не успевает рисовать, поэтому цветки стоят.",
            RayLoad.NoWaves => "Компьютер не успевает рисовать, поэтому цветки и волны стоят.",
            _ => null,
        };

    private void Set<T>(ref T field, T value)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        Changed?.Invoke();
    }
}

public sealed class RayTicker(Action start, Action stop)
{
    public bool Running { get; private set; }

    public long Frames { get; private set; }

    public void Want(bool moving)
    {
        if (moving == Running) return;
        Running = moving;
        if (moving) start();
        else stop();
    }

    public void Count() => Frames++;
}
