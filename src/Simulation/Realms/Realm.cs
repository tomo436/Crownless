namespace Crownless.Simulation.Realms;

/// <summary>Your realm. It is created with the first vassal, and your village is its capital.</summary>
public sealed class Realm
{
    public const int MaxNameLength = 20;

    /// <summary>Number of colours to choose from.</summary>
    public const int Colors = 6;

    /// <summary>Name of the capital and thus of the realm.</summary>
    public string Name { get; internal set; } = "";

    /// <summary>Colour number, starting at 0.</summary>
    public int Color { get; internal set; }
}
