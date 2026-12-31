namespace Crownless.Simulation.Realms;

// The order is stored in save games. Add new entries only at the end.
public enum TributeLevel : byte
{
    None,
    Low,
    Medium,
    High,
}

// The order is stored in save games. Add new entries only at the end.
public enum Unrest : byte
{
    None,
    /// <summary>No longer pays tribute.</summary>
    Refusing,
    /// <summary>May rise up any day.</summary>
    Rebellious,
}

/// <summary>What binds a village to you.</summary>
public sealed class Vassalage
{
    public const float MaxLoyalty = 100f;

    /// <summary>Below this no tribute is paid.</summary>
    public const float RefusesBelow = 25f;

    /// <summary>Below this a revolt threatens.</summary>
    public const float RevoltsBelow = 10f;

    /// <summary>How gladly the village belongs to you, from 0 to 100.</summary>
    public float Loyalty { get; internal set; }

    public TributeLevel Gold { get; internal set; } = TributeLevel.Low;

    public TributeLevel Goods { get; internal set; } = TributeLevel.Low;

    /// <summary>People the village sends you from spring to autumn.</summary>
    public TributeLevel Troops { get; internal set; }

    public Unrest Unrest => Loyalty < RevoltsBelow ? Unrest.Rebellious : Loyalty < RefusesBelow ? Unrest.Refusing : Unrest.None;

    /// <summary>What you have already been told about.</summary>
    internal Unrest KnownUnrest { get; set; }

    internal void ChangeLoyalty(float change) => Loyalty = Math.Clamp(Loyalty + change, 0f, MaxLoyalty);
}

/// <summary>Why the leader cannot negotiate a submission right now.</summary>
public enum NegotiationProblem
{
    None,
    /// <summary>The leader is not in this village.</summary>
    LeaderAway,
    AlreadyVassal,
    /// <summary>Nobody lives here any more, or there is fighting right now.</summary>
    NoOneToTalk,
    /// <summary>After turning you down they do not want to hear about it for a while.</summary>
    TooSoon,
    /// <summary>There is no prospect of success.</summary>
    Hopeless,
    /// <summary>It belongs to a foreign kingdom and is still loyal to it.</summary>
    HasLord,
}

/// <summary>How the chance of consent comes about, all in percentage points.</summary>
/// <param name="Strength">Your fighters compared with those of the village.</param>
/// <param name="Need">Hunger and raids make protection desirable.</param>
/// <param name="Chance">The sum including the base value, 0 without any prospect.</param>
public sealed record Consent(int Relation, int Reputation, int Charisma, int Strength, int Need, int Chance);
