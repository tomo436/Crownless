namespace Crownless.Simulation.World;

/// <summary>
/// Deposit on a tile. It never runs dry but blocks building. Climbing over it is possible, only slowly.
/// </summary>
public enum Deposit : byte
{
    None,
    Stone,
    Iron,
    /// <summary>Found only in the desert.</summary>
    Gold,
}
