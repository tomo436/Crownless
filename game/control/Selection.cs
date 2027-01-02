using Crownless.Simulation;
using Crownless.Simulation.Neighbors;

namespace Crownless;

/// <summary>What is selected in the world, or which decision is open. Usually only one of these is set.</summary>
public sealed record Selection
{
    private static readonly Selection Nothing = new();

    public int? PersonId { get; set; }
    public int? StructureId { get; set; }
    public int? EnemyId { get; set; }
    public int? SquadId { get; set; }
    public bool IsCamp { get; set; }
    public int? NeighborId { get; set; }

    /// <summary>Trading post the caravan panel is open for.</summary>
    public int? CaravanPostId { get; set; }

    /// <summary>Village the campaign panel is open for.</summary>
    public int? CampaignTargetId { get; set; }

    /// <summary>Victorious campaign that may decide the fate of a village.</summary>
    public int? SettledCampaignId { get; set; }

    /// <summary>Vassal selected in the realm panel, 0 for the first one, or null if it is closed.</summary>
    public int? VassalId { get; set; }
    public bool IsLord { get; set; }

    /// <summary>The selected army or group of settlers on the road.</summary>
    public Column? Column { get; set; }

    /// <summary>Where a daughter village is about to be founded.</summary>
    public SettlementPlan? Settlement { get; set; }

    public bool IsEmpty => this == Nothing;
}
