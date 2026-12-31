using Crownless.Simulation.Economy;
using Crownless.Simulation.World;

namespace Crownless.Simulation.Trade;

// The order is stored in save games. Add new entries only at the end.
public enum CaravanState : byte
{
    /// <summary>The carriers gather at the trading post. This is the only time to cancel.</summary>
    Gathering,
    Outbound,
    /// <summary>Has traded and is resting in the village.</summary>
    Resting,
    Returning,
}

/// <summary>Why no caravan can set out right now.</summary>
public enum CaravanProblem
{
    None,
    NotBuilt,
    /// <summary>One is already on the road from this trading post.</summary>
    Busy,
    Abandoned,
    Winter,
    /// <summary>It would not be back before winter.</summary>
    TooLate,
    /// <summary>Too few people are healthy and free.</summary>
    NoOne,
    TooHeavy,
    NotEnoughGoods,
    /// <summary>Provisions for the journey are missing.</summary>
    NotEnoughFood,
    Unreachable,
    /// <summary>The chosen squad is fleeing, already away or disbanded.</summary>
    NoEscort,
    /// <summary>The village is so hostile that it only accepts gifts.</summary>
    Hostile,
}

/// <summary>What the player tells a caravan to do.</summary>
/// <param name="Load">Goods to sell or give away.</param>
/// <param name="Purchases">Goods to bring back, as far as gold and room allow.</param>
/// <param name="Gold">Gold from storage, in addition to what it earns on the way.</param>
/// <param name="IsGift">Gives the cargo away instead of selling it.</param>
/// <param name="EscortId">Squad that protects it, or 0.</param>
public sealed record CaravanPlan(int NeighborId, int Carriers, IReadOnlyList<Goods> Load, IReadOnlyList<Goods> Purchases, int Gold = 0, bool IsGift = false, int EscortId = 0);

/// <summary>What changed hands in a village.</summary>
/// <param name="Sold">Goods sold or given away.</param>
public sealed record CaravanResult(IReadOnlyList<Goods> Sold, IReadOnlyList<Goods> Bought, int Earned, int Spent);

/// <summary>Several residents who take goods to a neighbouring village and return with others.</summary>
public sealed class Caravan
{
    public const int MaxCarriers = 3;

    /// <summary>Goods carried by the donkey each person leads. Gold and provisions do not count.</summary>
    public const int LoadPerCarrier = 30;

    /// <summary>Trading post it departs from. As each one sends only one, this is also its number.</summary>
    public required int Id { get; init; }

    public required CaravanPlan Plan { get; init; }

    public CaravanState State { get; internal set; }

    /// <summary>Everything it carries, including the gold.</summary>
    public Stock Cargo { get; } = new();

    public Stock Provisions { get; } = new();

    /// <summary>The route from the trading post to the village. The way back is the reverse, because the search is expensive.</summary>
    internal IReadOnlyList<TilePos> Route { get; init; } = [];

    /// <summary>Someone lies in wait at this position of the route on the current leg, 0 for nobody.</summary>
    internal int AmbushStep { get; set; }

    /// <summary>Number of highwaymen in the current ambush, otherwise 0.</summary>
    public int AmbushSize { get; internal set; }

    public bool IsUnderAttack => AmbushSize > 0;

    /// <summary>What was stolen during the current ambush.</summary>
    internal Stock Stolen { get; } = new();

    /// <summary>How long it still rests.</summary>
    internal int WaitTicks { get; set; }
}
