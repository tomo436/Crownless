using Crownless.Simulation.World;

namespace Crownless.Simulation;

/// <summary>What residents, animals and bandits have in common: they walk tile by tile and can be hurt.</summary>
public abstract class Creature
{
    public required int Id { get; init; }

    public abstract float MaxHealth { get; }
    public float Health { get; internal set; }

    /// <summary>Remaining ticks of the current stationary activity.</summary>
    public int WaitTicks { get; internal set; }

    /// <summary>Number of the opponent or 0. For residents an animal or bandit, for those a resident.</summary>
    public int TargetId { get; internal set; }

    /// <summary>Ticks until the next possible attack.</summary>
    internal int AttackCooldown { get; set; }

    public TilePos Tile { get; internal set; }

    /// <summary>Tiles still to walk, the nearest first.</summary>
    internal Queue<TilePos> Path { get; init; } = new();

    public TilePos? NextTile => Path.TryPeek(out TilePos next) ? next : null;
    public TilePos Destination => Path.Count > 0 ? Path.Last() : Tile;

    /// <summary>Elapsed and total ticks of the step to the next tile.</summary>
    public int StepElapsed { get; internal set; }
    public int StepDuration { get; internal set; }

    /// <summary>Below 1 is faster than a human.</summary>
    internal virtual float Pace => 1f;

    /// <summary>Stops on the current tile immediately.</summary>
    internal void Halt()
    {
        Path.Clear();
        StepElapsed = 0;
        StepDuration = 0;
        WaitTicks = 0;
    }
}
