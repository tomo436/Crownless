using Crownless.Simulation.People;
using Crownless.Simulation.World;

namespace Crownless.Simulation.Combat;

/// <summary>The battle for a foreign village, from the order to attack until the winner decides.</summary>
public sealed class Battle
{
    /// <summary>The campaign that attacked. After a victory it decides what happens.</summary>
    public required int CampaignId { get; init; }

    /// <summary>Number of defenders the village had at the start.</summary>
    public required int Defenders { get; init; }

    /// <summary>A vassal rises against your stationed squads. There is nothing to decide afterwards.</summary>
    public bool IsRevolt { get; init; }

    /// <summary>The village has surrendered and awaits the decision.</summary>
    public bool IsWon { get; internal set; }

    /// <summary>Ticks since anyone last attacked.</summary>
    internal int QuietTicks { get; set; }
}

// The order is stored in save games. Add new entries only at the end.
public enum DefenderState : byte
{
    /// <summary>Defends their village.</summary>
    Standing,
    /// <summary>Runs home and no longer fights.</summary>
    Fleeing,
    /// <summary>Lies wounded on the ground and is spared.</summary>
    Down,
}

/// <summary>A resident of a foreign village who defends it or marches against yours with an army. Exists only for that long.</summary>
public sealed class Defender : Enemy
{
    public const float FullHealth = Resident.MaxNeed;

    public Defender() => Health = MaxHealth;

    public override float MaxHealth => FullHealth;

    public required int NeighborId { get; init; }

    /// <summary>Belongs to an army marching against your village instead of defending their own.</summary>
    public bool IsInvader { get; init; }

    public DefenderState State { get; internal set; }

    /// <summary>Comes from the village's supplies.</summary>
    public Weapon Weapon { get; internal set; }

    /// <summary>Number of the figure, interpreted only by the presentation.</summary>
    public int Look { get; init; }

    public bool IsFemale { get; init; }

    /// <summary>Awaits the attackers here.</summary>
    internal TilePos Post { get; init; }

    public override bool IsLeaving => State != DefenderState.Standing;
    public override bool IsHunting => State == DefenderState.Standing && (IsInvader || TargetId != 0);
    internal override float Strength => Weapon == Weapon.None ? 1f : 1.5f;
}

/// <summary>What happens to a defeated village.</summary>
public enum Settlement
{
    Spare,
    /// <summary>Takes supplies.</summary>
    Plunder,
    /// <summary>The village becomes your vassal. All its people stay there.</summary>
    Subjugate,
}
