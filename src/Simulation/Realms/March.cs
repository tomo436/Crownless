namespace Crownless.Simulation.Realms;

/// <summary>People one village sends along with an army.</summary>
public sealed record Contingent(int VillageId, int Count);

/// <summary>
/// An army of a foreign kingdom marching from its capital to just outside another village.
/// It moves as a whole, and the battle at the destination is only calculated.
/// </summary>
public sealed class March : Column
{
    /// <summary>The village it marches against.</summary>
    public required int VillageId { get; init; }

    /// <summary>The village belongs to an enemy kingdom. Otherwise it is your vassal or ally.</summary>
    public required bool IsWar { get; init; }

    /// <summary>Until then the army gathers in the capital.</summary>
    public required long StartsTick { get; init; }

    /// <summary>Empty until departure. These fighters are missing from their own villages.</summary>
    public IReadOnlyList<Contingent> Contingents { get; internal set; } = [];

    public override int Size => Contingents.Sum(c => c.Count);

    public bool HasStarted => Contingents.Count > 0;
}
