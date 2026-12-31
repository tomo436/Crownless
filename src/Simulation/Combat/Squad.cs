using Crownless.Simulation.World;

namespace Crownless.Simulation.Combat;

// The order is stored in save games. Add new orders only at the end.
public enum SquadOrder : byte
{
    /// <summary>Stands in one place and fights whatever comes close.</summary>
    Hold,
    /// <summary>Pursues an animal and then the others nearby.</summary>
    Attack,
    /// <summary>Runs to the fire without fighting.</summary>
    Retreat,
}

/// <summary>A group of residents who receive orders together. Membership is stored with the residents.</summary>
public sealed class Squad
{
    public const int MaxMembers = 8;
    public const float MaxMorale = 100f;

    /// <summary>Lowest free number, reused after disbanding.</summary>
    public required int Id { get; init; }

    /// <summary>Professional soldiers always stand ready, the militia only until the all-clear.</summary>
    public bool IsProfessional { get; init; }

    public SquadOrder Order { get; internal set; }

    /// <summary>Place the squad holds or gathers at after a fight.</summary>
    public TilePos Position { get; internal set; }

    /// <summary>Attacked animal or 0.</summary>
    public int TargetId { get; internal set; }

    /// <summary>From 0 to 100. If it drops too low, the squad flees and no longer follows orders.</summary>
    public float Morale { get; internal set; }

    public bool IsRouted { get; internal set; }

    /// <summary>Caravan the squad escorts, or 0. It follows no orders until it returns.</summary>
    public int CaravanId { get; internal set; }

    public bool IsEscorting => CaravanId != 0;

    /// <summary>Campaign the squad belongs to, or 0.</summary>
    public int CampaignId { get; internal set; }

    /// <summary>Vassal that sent this squad as tribute, or 0.</summary>
    public int VassalId { get; init; }

    public bool IsLevy => VassalId != 0;

    /// <summary>Always stands ready and never works.</summary>
    public bool IsStanding => IsProfessional || IsLevy;

    /// <summary>With a caravan or on a campaign, even while still gathering for it.</summary>
    public bool IsAway => IsEscorting || CampaignId != 0;
}
