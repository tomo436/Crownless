using Crownless.Simulation.Economy;
using Crownless.Simulation.World;

namespace Crownless.Simulation.Combat;

// The order is stored in save games. Add new entries only at the end.
public enum CampaignState : byte
{
    /// <summary>The squads gather at the storage and pack provisions. This is the only time to cancel.</summary>
    Gathering,
    Outbound,
    /// <summary>Camps outside the foreign village. The squads take orders again here.</summary>
    Camping,
    Returning,
}

/// <summary>Why no campaign can set out right now.</summary>
public enum CampaignProblem
{
    None,
    NoSquad,
    /// <summary>A chosen squad is fleeing, already away or disbanded.</summary>
    SquadBusy,
    Abandoned,
    Winter,
    /// <summary>It would not be back before winter.</summary>
    TooLate,
    /// <summary>Provisions are missing.</summary>
    NotEnoughFood,
    Unreachable,
}

/// <summary>Why a campaign turns back on its own.</summary>
public enum TurnBackReason
{
    Provisions,
    Winter,
    /// <summary>Nobody can fight any more.</summary>
    Wounded,
}

/// <summary>Several squads that march to a foreign village and back together, with provisions.</summary>
public sealed class Campaign
{
    /// <summary>Number of days the provisions last outside the village.</summary>
    public const int DaysOfStay = 3;

    /// <summary>Lowest free number, reused after the return.</summary>
    public required int Id { get; init; }

    /// <summary>The village it marches to.</summary>
    public required int NeighborId { get; init; }

    public CampaignState State { get; internal set; }

    public Stock Provisions { get; } = new();

    /// <summary>Loot, stored when the campaign comes home.</summary>
    public Stock Cargo { get; } = new();

    /// <summary>The route from the storage to just outside the village. The way back is the reverse.</summary>
    public required IReadOnlyList<TilePos> Route { get; init; }

    /// <summary>Its own fire burns here, outside the village.</summary>
    public TilePos CampSite => Route[^1];

    /// <summary>Latest time until which the squads gather.</summary>
    internal int WaitTicks { get; set; }
}
