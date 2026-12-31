using Crownless.Simulation.Economy;
using Crownless.Simulation.World;

namespace Crownless.Simulation.Combat;

// The order is stored in save games. Add new entries only at the end.
public enum BanditState : byte
{
    /// <summary>Guards the camp and attacks anyone who comes too close.</summary>
    Guarding,
    /// <summary>Is on the way to the village or plundering it.</summary>
    Raiding,
    /// <summary>Carries loot to the camp.</summary>
    Returning,
    /// <summary>Runs away wounded or disheartened.</summary>
    Fleeing,
    /// <summary>Ambushes a caravan on the road.</summary>
    Ambushing,
}

public sealed class Bandit : Enemy
{
    public const float FullHealth = 80f;

    internal static readonly Attack Club = new(1, 8, 13, 16);

    /// <summary>Slower when carrying loot, so there is still a chance to catch up.</summary>
    private const float LoadedPace = 1.2f;

    public Bandit() => Health = MaxHealth;

    public override float MaxHealth => FullHealth;

    public BanditState State { get; internal set; }

    /// <summary>Number of the figure, interpreted only by the presentation.</summary>
    public int Look { get; init; }

    /// <summary>Loot in hand.</summary>
    public Goods? Carrying { get; internal set; }

    /// <summary>Caravan this bandit lay in wait for, or 0. If set, the bandit belongs to no camp.</summary>
    public int CaravanId { get; init; }

    /// <summary>Ticks already spent rummaging through other people's goods.</summary>
    internal int SearchTicks { get; set; }

    public override bool IsLeaving => State == BanditState.Fleeing;
    public override bool IsHunting => State is BanditState.Raiding or BanditState.Ambushing || (State == BanditState.Guarding && TargetId != 0);
    internal override float Strength => 1.5f;
    internal override float Pace => Carrying is null ? 1f : LoadedPace;
}

/// <summary>The bandit camp far outside the village. There is at most one at a time.</summary>
public sealed class BanditCamp
{
    /// <summary>Occupies 2 by 2 tiles like a building, but can be walked through.</summary>
    public const int Size = Structure.Size;

    /// <summary>Top left tile.</summary>
    public required TilePos Position { get; init; }

    /// <summary>What the bandits have looted so far.</summary>
    public Stock Loot { get; } = new();

    /// <summary>The next raid starts at this tick.</summary>
    public long NextRaidTick { get; internal set; }

    /// <summary>What their messenger demands for staying away. Empty while no messenger is there.</summary>
    public IReadOnlyList<Goods> Demand { get; internal set; } = [];

    public bool IsDemanding => Demand.Count > 0;

    /// <summary>Has already turned down an offer to move to the village.</summary>
    public bool HasRefused { get; internal set; }

    /// <summary>How often the village has already paid. They demand more every time.</summary>
    public int Payments { get; internal set; }

    /// <summary>Number of bandits who set out for the current raid, otherwise 0.</summary>
    public int RaidSize { get; internal set; }

    public bool IsRaiding => RaidSize > 0;

    /// <summary>Loot of the current raid.</summary>
    internal Stock Plundered { get; } = new();

    /// <summary>Days since the last bandit lived here.</summary>
    internal int EmptyDays { get; set; }

    public bool Contains(TilePos tile) => DistanceTo(tile) == 0;

    internal TilePos Door => new(Position.X, Position.Y + Size);

    internal int DistanceTo(TilePos tile)
    {
        int dx = Math.Max(Math.Max(Position.X - tile.X, tile.X - (Position.X + Size - 1)), 0);
        int dy = Math.Max(Math.Max(Position.Y - tile.Y, tile.Y - (Position.Y + Size - 1)), 0);
        return Math.Max(dx, dy);
    }
}
