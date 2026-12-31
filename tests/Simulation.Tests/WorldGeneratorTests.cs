using System.Collections.Concurrent;
using Crownless.Simulation.World;
using Xunit;

namespace Crownless.Simulation.Tests;

public class WorldGeneratorTests
{
    private static readonly int[] Seeds =
        [int.MinValue, -1, 0, 1, 2, 3, 7, 42, 99, 1337, 4711, 12345, 99999, 1_000_003, int.MaxValue];

    public static TheoryData<int> AllSeeds => new(Seeds);

    // Worlds do not change after they are generated, so one per seed is enough.
    private static readonly ConcurrentDictionary<int, WorldMap> Worlds = new();

    private static WorldMap World(int seed) => Worlds.GetOrAdd(seed, s => WorldGenerator.Generate(s));

    [Fact]
    public void SameSeedGivesSameWorld() =>
        Assert.Equal(Snapshot(WorldGenerator.Generate(42)), Snapshot(WorldGenerator.Generate(42)));

    [Fact]
    public void DifferentSeedsGiveDifferentWorlds()
    {
        var worlds = Seeds.Select(seed => Snapshot(World(seed))).ToList();
        Assert.Equal(worlds.Count, worlds.Distinct().Count());
    }

    [Theory]
    [MemberData(nameof(AllSeeds))]
    public void StartAreaIsFreeGrass(int seed)
    {
        WorldMap map = World(seed);
        for (int y = map.Start.Y - WorldGenerator.StartHalfHeight; y <= map.Start.Y + WorldGenerator.StartHalfHeight; y++)
        {
            for (int x = map.Start.X - WorldGenerator.StartHalfWidth; x <= map.Start.X + WorldGenerator.StartHalfWidth; x++)
            {
                Assert.Equal(Terrain.Grass, map.GetTerrain(x, y));
                Assert.False(map.HasTree(x, y));
            }
        }
    }

    [Theory]
    [MemberData(nameof(AllSeeds))]
    public void WorldIsSurroundedByWater(int seed)
    {
        WorldMap map = World(seed);
        for (int i = 0; i < map.Width; i++)
        {
            Assert.True(map.GetTerrain(i, 0).IsWater());
            Assert.True(map.GetTerrain(i, map.Height - 1).IsWater());
            Assert.True(map.GetTerrain(0, i).IsWater());
            Assert.True(map.GetTerrain(map.Width - 1, i).IsWater());
        }
    }

    [Theory]
    [MemberData(nameof(AllSeeds))]
    public void WorldHasPlayableMixOfLandAndForest(int seed)
    {
        WorldMap map = World(seed);
        var tiles = Tiles(map).ToList();
        double land = tiles.Count(t => !t.Terrain.IsWater()) / (double)tiles.Count;
        double forest = tiles.Count(t => t.Terrain == Terrain.ForestFloor) / (double)tiles.Count;

        Assert.InRange(land, 0.35, 0.85);
        Assert.InRange(forest, 0.05, 0.50);
    }

    [Theory]
    [MemberData(nameof(AllSeeds))]
    public void StartHasWoodNearby(int seed)
    {
        WorldMap map = World(seed);
        int trees = 0;
        for (int y = map.Start.Y - 24; y <= map.Start.Y + 24; y++)
        {
            for (int x = map.Start.X - 24; x <= map.Start.X + 24; x++)
            {
                if (map.Contains(x, y) && map.HasTree(x, y)) trees++;
            }
        }
        Assert.True(trees >= 40, $"Seed {seed}: only {trees} trees nearby.");
    }

    [Theory]
    [MemberData(nameof(AllSeeds))]
    public void TreesGrowOnlyOnFertileGround(int seed) =>
        Assert.All(Tiles(World(seed)).Where(t => t.Tree), t => Assert.True(t.Terrain.IsFertile()));

    [Fact]
    public void WorksForSmallestAndNonSquareMaps()
    {
        foreach (int seed in Seeds)
        {
            Assert.Equal(64, WorldGenerator.Generate(seed, 64, 64).Width);
            Assert.Equal(200, WorldGenerator.Generate(seed, 90, 200).Height);
        }
    }

    [Fact]
    public void RejectsTooSmallMaps() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => WorldGenerator.Generate(1, 63, 256));

    [Fact]
    public void AccessOutsideTheMapThrows() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new WorldMap(64, 64, 0).GetTerrain(64, 0));

    private static IEnumerable<(Terrain Terrain, bool Tree)> Tiles(WorldMap map) =>
        from y in Enumerable.Range(0, map.Height)
        from x in Enumerable.Range(0, map.Width)
        select (map.GetTerrain(x, y), map.HasTree(x, y));

    private static string Snapshot(WorldMap map) =>
        map.Start + string.Concat(Tiles(map).Select(t => (char)('A' + (int)t.Terrain * 2 + (t.Tree ? 1 : 0))));
}
