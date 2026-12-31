using Crownless.Simulation.Time;

namespace Crownless.Simulation.Realms;

/// <summary>King or queen of a foreign kingdom. Rulers grow a year older with every year of the game.</summary>
public sealed class Ruler
{
    public required string Name { get; init; }

    public required bool IsFemale { get; init; }

    /// <summary>Usually before the start of the game, so negative.</summary>
    internal long BornTick { get; init; }

    /// <summary>In years.</summary>
    public int GetAge(GameDate date) => (int)((date.Tick - BornTick) / GameDate.TicksPerYear);
}
