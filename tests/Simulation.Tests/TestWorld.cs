using Crownless.Simulation.World;

namespace Crownless.Simulation.Tests;

internal static class TestWorld
{
    /// <summary>World 42 with a plain east of the village. It has to be open before the game starts, otherwise drained water counts as unreachable.</summary>
    public static GameState NewGameWithPlain()
    {
        WorldMap map = WorldGenerator.Generate(42);
        for (int x = 8; x < 40; x++)
        {
            for (int y = -4; y <= 4; y++)
            {
                map.SetBiome(new TilePos(map.Start.X + x, map.Start.Y + y), Biome.Grassland);
                map.SetTerrain(map.Start.X + x, map.Start.Y + y, Terrain.Grass);
                map.SetTree(map.Start.X + x, map.Start.Y + y, false);
            }
        }
        return GameState.NewGame(map);
    }
}
