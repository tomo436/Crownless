using Crownless.Simulation.Economy;
using Crownless.Simulation.People;
using Crownless.Simulation.World;

namespace Crownless.Simulation.Realms;

/// <summary>A kingdom founded by a neighbouring village. It is named after its capital.</summary>
public sealed class Kingdom
{
    /// <summary>Most foreign kingdoms that can exist at the same time.</summary>
    public const int MaxCount = 2;

    public const int MaxVassals = 3;

    /// <summary>Village that rules over the others.</summary>
    public required int CapitalId { get; init; }

    /// <summary>Colour number, starting at 0. Every foreign kingdom has its own.</summary>
    public required int Color { get; init; }

    /// <summary>What it demands from its vassals. Greedy lords face revolts more often.</summary>
    internal TributeLevel Tribute { get; init; } = TributeLevel.Low;

    /// <summary>Before this it attacks no further village.</summary>
    internal long NextConquestTick { get; set; }

    /// <summary>Until then it leaves you and your vassals alone.</summary>
    public long PeaceUntilTick { get; internal set; }

    /// <summary>You attacked one of its villages. Nothing deters it any more.</summary>
    public bool IsAngry { get; internal set; }

    /// <summary>How often you have already paid. It demands more every time.</summary>
    internal int Payments { get; set; }

    /// <summary>How often you have bought time with a gift since the last decision.</summary>
    internal int Delays { get; set; }

    /// <summary>March against one of your vassals, or null.</summary>
    public March? March { get; internal set; }
}

/// <summary>An army is on its way to one of your vassals. The battle there is only calculated.</summary>
public sealed record March(int VillageId, long ArrivesTick);

/// <summary>Binds a neighbouring village to another one. For your own vassals only <see cref="Vassalage"/> applies.</summary>
public sealed class Fealty
{
    /// <summary>Capital of the kingdom it belongs to.</summary>
    public required int LordId { get; init; }

    public required Vassalage Bond { get; init; }
}

public enum EnvoyAnswer
{
    /// <summary>Gives everything demanded. A long peace follows in return.</summary>
    Pay,
    /// <summary>Buys some time with a small gift.</summary>
    Gift,
    /// <summary>An army sets out afterwards.</summary>
    Refuse,
    /// <summary>Your village becomes its vassal.</summary>
    Submit,
}

/// <summary>Envoy of a foreign kingdom waiting for your answer by the campfire.</summary>
public sealed class Envoy
{
    public required Resident Person { get; init; }

    public int Id => Person.Id;

    /// <summary>Capital of the kingdom that sent the envoy.</summary>
    public required int KingdomId { get; init; }

    public required IReadOnlyList<Goods> Demand { get; init; }

    public required IReadOnlyList<Goods> Gift { get; init; }

    /// <summary>Number of fighters who come if you refuse.</summary>
    public required int ArmySize { get; init; }

    /// <summary>Not answering by then counts as a refusal. Applies only after arrival.</summary>
    public long LeavesTick { get; internal set; }

    /// <summary>Stands by the fire and waits.</summary>
    public bool IsWaiting { get; internal set; }

    public bool IsLeaving { get; internal set; }
}

// The order is stored in save games. Add new entries only at the end.
public enum InvasionState : byte
{
    /// <summary>The army is still gathering in the capital.</summary>
    Preparing,
    Marching,
    /// <summary>Attacks your village.</summary>
    Attacking,
    /// <summary>Everyone goes home.</summary>
    Returning,
}

/// <summary>An army marching against your village. Its fighters are missing from their own villages for that long.</summary>
public sealed class Invasion
{
    public required int KingdomId { get; init; }

    /// <summary>Most fighters that set out.</summary>
    public int Size { get; internal set; }

    public InvasionState State { get; internal set; }

    /// <summary>It comes because you rose against your lord.</summary>
    public bool IsPunishment { get; init; }

    /// <summary>It sets out then.</summary>
    public required long StartsTick { get; init; }

    /// <summary>Shared route from the capital to just outside your village, empty until departure.</summary>
    public IReadOnlyList<TilePos> Route { get; internal set; } = [];

    /// <summary>Ticks since the army started attacking.</summary>
    internal int AttackTicks { get; set; }

    /// <summary>Ticks it has stood at your storage without anyone fighting. Before that, ticks since most of them have been waiting outside the village.</summary>
    internal int SiegeTicks { get; set; }
}
