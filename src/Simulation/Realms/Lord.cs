namespace Crownless.Simulation.Realms;

/// <summary>Your lord: the foreign kingdom whose vassal your village currently is.</summary>
public sealed class Lord
{
    /// <summary>Capital of the kingdom.</summary>
    public required int KingdomId { get; init; }

    /// <summary>What the lord takes from your supplies.</summary>
    public required TributeLevel Tribute { get; set; }

    /// <summary>After a year without a revolt the lord demands a little less.</summary>
    internal long NextEasingTick { get; set; }
}

/// <summary>Why you cannot break away from your lord right now.</summary>
public enum FreedomProblem
{
    None,
    NoLord,
    /// <summary>The lord's army is still nearby or on its way home.</summary>
    ArmyNear,
    NotEnoughGold,
}

public enum FreedomReason
{
    Ransom,
    /// <summary>The lord could no longer raise an army.</summary>
    LordTooWeak,
    /// <summary>The lord's kingdom no longer exists.</summary>
    KingdomFell,
}
