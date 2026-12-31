using Crownless.Simulation.People;

namespace Crownless.Simulation.Combat;

/// <summary>A defeated fighter held by the winner for a limited time. Captives do not have to work.</summary>
public sealed class Captive
{
    /// <summary>Longest time anyone is held, counted from the day of arrival.</summary>
    public const int MaxDays = 10;

    /// <summary>How often a captive can be asked to stay.</summary>
    public const int MaxRefusals = 2;

    public required Resident Person { get; init; }

    public int Id => Person.Id;

    /// <summary>One of ours in a foreign village. Otherwise the captive comes from there and is held by us.</summary>
    public bool IsOurs { get; init; }

    /// <summary>The village that holds the captive or that they come from.</summary>
    public required int NeighborId { get; init; }

    /// <summary>Campaign currently bringing the captive to the village, or 0.</summary>
    public int CampaignId { get; internal set; }

    /// <summary>Captivity ends then. Counts only after arrival.</summary>
    public long EndTick { get; internal set; }

    /// <summary>How often the captive has already refused to stay with us.</summary>
    public int Refusals { get; internal set; }
}
