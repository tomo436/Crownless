namespace Crownless.Simulation.World;

/// <summary>Landscape a tile lies in. The ground itself is described by <see cref="Terrain"/>.</summary>
public enum Biome : byte
{
    /// <summary>Grassland and forest. Grain grows only here, and the player starts here.</summary>
    Grassland,
    Mountains,
    Snow,
    Desert,
}
