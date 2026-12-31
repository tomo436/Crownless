using Crownless.Simulation.People;
using Crownless.Simulation.World;

namespace Crownless.Simulation.Recruiting;

// The order of these enumerations is stored in save games. Add new entries only at the end.

public enum StrangerKind : byte
{
    /// <summary>Moves on after a few days.</summary>
    Wanderer,
    /// <summary>Stays longer and is easier to persuade.</summary>
    Homeless,
    /// <summary>Comes from a neighbouring village where there is nothing left to eat.</summary>
    Refugee,
}

/// <summary>A stranger near the village whom the leader can talk to.</summary>
public sealed class Stranger
{
    /// <summary>Moves on after this many rejected offers.</summary>
    public const int MaxFailedOffers = 2;

    /// <summary>The person. If they move to the village, exactly this person becomes a resident.</summary>
    public required Resident Person { get; init; }

    public StrangerKind Kind { get; init; }
    public Wish Wish { get; init; }

    /// <summary>Name of the village a refugee comes from, otherwise null.</summary>
    public string? Origin { get; init; }

    /// <summary>Stays around this tile.</summary>
    public TilePos Camp { get; init; }

    /// <summary>Moves on from this tick.</summary>
    public long LeavesTick { get; init; }

    public int Id => Person.Id;

    /// <summary>Whether the leader has already asked about the wish.</summary>
    public bool IsWishKnown { get; internal set; }

    public bool HasEaten { get; internal set; }
    public int FailedOffers { get; internal set; }

    /// <summary>Is on the way away from the village.</summary>
    public bool IsLeaving { get; internal set; }

    public bool IsOpenToTalk => FailedOffers < MaxFailedOffers;
}
