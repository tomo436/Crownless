namespace Crownless.Simulation.World;

public enum Terrain : byte
{
    DeepWater,
    ShallowWater,
    Sand,
    Grass,
    ForestFloor,
    Path,
    Field,
    /// <summary>Steep rock face in the mountains that nobody can cross.</summary>
    Cliff,
}

public static class TerrainExtensions
{
    public static bool IsWater(this Terrain terrain) =>
        terrain is Terrain.DeepWater or Terrain.ShallowWater;

    /// <summary>Nobody gets through here, and nothing can stand here.</summary>
    public static bool IsBarrier(this Terrain terrain) => terrain.IsWater() || terrain == Terrain.Cliff;

    /// <summary>Ground on which trees can grow and buildings can stand.</summary>
    public static bool IsFertile(this Terrain terrain) =>
        terrain is Terrain.Grass or Terrain.ForestFloor;
}
