namespace Crownless.Simulation.Realms;

/// <summary>A war between two foreign kingdoms.</summary>
public sealed class War
{
    /// <summary>The kingdom that declared the war.</summary>
    public required WarSide Attacker { get; init; }

    public required WarSide Defender { get; init; }

    public required long StartTick { get; init; }

    /// <summary>The side of this kingdom, or null if it is not involved.</summary>
    public WarSide? SideOf(Kingdom kingdom) => Attacker.KingdomId == kingdom.CapitalId ? Attacker : Defender.KingdomId == kingdom.CapitalId ? Defender : null;

    /// <summary>The capital of the opponent.</summary>
    public int OpponentOf(Kingdom kingdom) => Attacker.KingdomId == kingdom.CapitalId ? Defender.KingdomId : Attacker.KingdomId;
}

public sealed class WarSide
{
    public const float MaxWeariness = 100f;

    /// <summary>Capital of the kingdom.</summary>
    public required int KingdomId { get; init; }

    /// <summary>From 0 to 100. Whoever has had enough makes peace.</summary>
    public float Weariness { get; internal set; }

    /// <summary>Before this it sends no further army.</summary>
    internal long NextMarchTick { get; set; }

    internal void Tire(float change) => Weariness = Math.Clamp(Weariness + change, 0f, MaxWeariness);
}
