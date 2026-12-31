namespace Crownless.Simulation.Realms;

/// <summary>What binds a free village or a foreign kingdom to you as an equal. Both sides help each other.</summary>
public sealed class Alliance
{
    /// <summary>At most this many alliances at a time.</summary>
    public const int MaxCount = 3;

    public const float MaxTrust = 100f;

    /// <summary>Below this an ally no longer sends you fighters.</summary>
    public const float HelpsFrom = 25f;

    /// <summary>Below this an ally ends the alliance.</summary>
    public const float EndsBelow = 10f;

    /// <summary>How much the ally relies on you, from 0 to 100. Whoever helps gains trust, whoever only takes loses it.</summary>
    public float Trust { get; internal set; }

    internal void ChangeTrust(float change) => Trust = Math.Clamp(Trust + change, 0f, MaxTrust);
}

/// <summary>Why the leader cannot negotiate an alliance right now.</summary>
public enum AllianceProblem
{
    None,
    /// <summary>The leader is not in this village.</summary>
    LeaderAway,
    AlreadyAllied,
    OwnVassal,
    /// <summary>Nobody lives here any more, or there is fighting right now.</summary>
    NoOneToTalk,
    /// <summary>As a vassal you cannot enter into alliances.</summary>
    YouHaveLord,
    /// <summary>It is a vassal itself.</summary>
    HasLord,
    /// <summary>It is angry with you, makes demands or sends an army.</summary>
    Quarrel,
    /// <summary>You are already allied with another kingdom.</summary>
    OtherKingdom,
    TooMany,
    /// <summary>After turning you down they do not want to hear about it for a while.</summary>
    TooSoon,
    /// <summary>There is no prospect of success.</summary>
    Hopeless,
}

public enum AllianceEnd
{
    /// <summary>You broke it, possibly by attacking.</summary>
    Broken,
    /// <summary>The ally no longer trusts you or no longer likes you.</summary>
    Distrust,
    /// <summary>The ally belongs to a kingdom now.</summary>
    Conquered,
    /// <summary>You belong to a lord now.</summary>
    YouHaveLord,
    /// <summary>Nobody lives there any more.</summary>
    Abandoned,
}

/// <summary>How the chance of an alliance comes about, all in percentage points.</summary>
/// <param name="Enemy">A foreign kingdom threatens you both.</param>
/// <param name="Trade">You have been there within the last year.</param>
/// <param name="Chance">The sum including the base value, 0 without any prospect.</param>
public sealed record AllianceInterest(int Relation, int Reputation, int Charisma, int Enemy, int Trade, int Chance);

// The order is stored in save games. Add new entries only at the end.
public enum PleaState : byte
{
    /// <summary>You have not answered yet.</summary>
    Asked,
    Promised,
    Refused,
}

/// <summary>An ally is about to be attacked and asks you for help.</summary>
public sealed class Plea
{
    public required int VillageId { get; init; }

    /// <summary>Capital of the kingdom whose army is coming, or 0 for bandits.</summary>
    public required int KingdomId { get; init; }

    /// <summary>Number of bandits, or of fighters the kingdom could send.</summary>
    public required int Strength { get; init; }

    /// <summary>When the bandits strike. An army arrives when it arrives.</summary>
    public required long StrikesTick { get; init; }

    public PleaState State { get; internal set; }
}

/// <summary>Comes to your campfire from an ally who needs help, or from a village that offers an alliance.</summary>
public sealed class Messenger : Herald
{
    public required int VillageId { get; init; }

    /// <summary>The village offers an alliance. Otherwise it asks for help.</summary>
    public required bool IsOffer { get; init; }
}
