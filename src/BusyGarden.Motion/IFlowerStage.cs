namespace BusyGarden.Motion;

/// <summary>What the sign of a program shows of its work. Each flower has its own: ILanternStage, IEyeStage.</summary>
public interface IFlowerStage
{
    bool Moving(double now);

    /// <summary>Something has begun: the signs start to ask for frames.</summary>
    event Action? Changed;
}
