using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using Crownless.Simulation.Economy;
using Crownless.Simulation.Saving;
using Crownless.Simulation.World;
using Xunit;

namespace Crownless.Simulation.Tests;

public class BiomeTests
{
    private static readonly int[] Seeds = [int.MinValue, -1, 0, 1, 2, 3, 7, 42, 99, 1337, 4711, 12345, 99999, 1_000_003, int.MaxValue];
    private static readonly ConcurrentDictionary<int, (WorldMap Map, bool[] Reached)> Worlds = new();

    public static TheoryData<int> AllSeeds => new(Seeds);

    [Theory]
    [MemberData(nameof(AllSeeds))]
    public void EveryBiomeCanBeReachedOnFoot(int seed)
    {
        (WorldMap map, bool[] reached) = World(seed);
        Dictionary<Biome, int> sizes = Tiles(map).Where(t => reached[t.Y * map.Width + t.X]).GroupBy(map.GetBiome).ToDictionary(g => g.Key, g => g.Count());
        Assert.All(Enum.GetValues<Biome>(), b => Assert.True(sizes.GetValueOrDefault(b) > 3000, $"{b}: only {sizes.GetValueOrDefault(b)} tiles"));
    }

    [Theory]
    [MemberData(nameof(AllSeeds))]
    public void VillageStartsInGrassland(int seed)
    {
        WorldMap map = World(seed).Map;
        List<TilePos> near = Tiles(map).Where(t => Math.Abs(t.X - map.Start.X) <= 30 && Math.Abs(t.Y - map.Start.Y) <= 30).ToList();
        Assert.Equal(Biome.Grassland, map.GetBiome(map.Start));
        Assert.True(near.Count(t => map.GetBiome(t) == Biome.Grassland) > near.Count * 0.8);
    }

    [Theory]
    [MemberData(nameof(AllSeeds))]
    public void DepositsFitTheirBiome(int seed)
    {
        (WorldMap map, bool[] reached) = World(seed);
        List<TilePos> gold = Tiles(map).Where(t => map.GetDeposit(t) == Deposit.Gold).ToList();
        int reachable = gold.Count(t => reached[t.Y * map.Width + t.X]);
        Assert.True(reachable >= 5, $"Only {reachable} tiles with gold");
        // A group at the border may stick out by a few tiles.
        Assert.True(gold.Count(t => map.GetBiome(t) == Biome.Desert) > gold.Count * 0.9, "Gold outside the desert");
        Assert.True(IronDensity(Biome.Mountains) > 1.5 * IronDensity(Biome.Grassland), $"Iron in the mountains {IronDensity(Biome.Mountains):P2}, in grassland {IronDensity(Biome.Grassland):P2}");

        double IronDensity(Biome biome)
        {
            List<TilePos> tiles = Tiles(map).Where(t => map.GetBiome(t) == biome && reached[t.Y * map.Width + t.X]).ToList();
            return tiles.Count(t => map.GetDeposit(t) == Deposit.Iron) / (double)tiles.Count;
        }
    }

    [Fact]
    public void CliffsStandOnlyInTheMountainsAndBlockTheWay()
    {
        WorldMap map = World(42).Map;
        List<TilePos> cliffs = Tiles(map).Where(t => map.GetTerrain(t.X, t.Y) == Terrain.Cliff).ToList();
        Assert.True(cliffs.Count > 200);
        Assert.All(cliffs, t => Assert.True(map.GetBiome(t) == Biome.Mountains && !map.IsWalkable(t) && !map.HasTree(t.X, t.Y)));
    }

    /// <summary>Mountains belong together: no scattered crumbs and no walls one tile wide.</summary>
    [Theory]
    [MemberData(nameof(AllSeeds))]
    public void MountainsStandInLargeGroups(int seed)
    {
        WorldMap map = World(seed).Map;
        HashSet<TilePos> left = Tiles(map).Where(t => map.GetTerrain(t.X, t.Y) == Terrain.Cliff).ToHashSet(), all = left.ToHashSet();
        Assert.True(all.Count > 1000, $"Only {all.Count} tiles of rock");
        // Every tile of rock lies close to a spot where the mountain is at least seven tiles thick.
        HashSet<TilePos> solid = all.Where(t => Around(t, 3).All(n => all.Contains(n) || !map.Contains(n.X, n.Y))).ToHashSet();
        Assert.DoesNotContain(all, t => !Around(t, 5).Any(solid.Contains));
        while (left.Count > 0)
        {
            var open = new Queue<TilePos>([left.First()]);
            left.Remove(open.Peek());
            int size = 0;
            while (open.TryDequeue(out TilePos tile))
            {
                size++;
                foreach (TilePos next in new[] { tile with { X = tile.X + 1 }, tile with { X = tile.X - 1 }, tile with { Y = tile.Y + 1 }, tile with { Y = tile.Y - 1 } })
                {
                    if (left.Remove(next)) open.Enqueue(next);
                }
            }
            Assert.True(size >= 150, $"A mountain of only {size} tiles");
        }

        static IEnumerable<TilePos> Around(TilePos tile, int distance) =>
            from y in Enumerable.Range(tile.Y - distance, 2 * distance + 1) from x in Enumerable.Range(tile.X - distance, 2 * distance + 1) select new TilePos(x, y);
    }

    [Fact]
    public void NoGrainGrowsInTheMountains()
    {
        GameState game = GameState.NewGame(WorldGenerator.Generate(42));
        game.Stock[Resource.Wood] = 100;
        var place = new TilePos(game.Map.Start.X + 3, game.Map.Start.Y + 2);
        Assert.Equal(PlacementResult.Ok, game.CheckPlacement(StructureKind.Farmhouse, place));
        foreach (TilePos tile in Tiles(game.Map).Where(t => Math.Abs(t.X - place.X) < 9 && Math.Abs(t.Y - place.Y) < 9)) game.Map.SetBiome(tile, Biome.Mountains);
        Assert.Equal(PlacementResult.Infertile, game.CheckPlacement(StructureKind.Farmhouse, place));
        Assert.Equal(PlacementResult.Ok, game.CheckPlacement(StructureKind.Hut, place));
    }

    [Fact]
    public void BiomesSurviveSavingAndOldMapsAreGrassland()
    {
        GameState game = GameState.NewGame(7);
        string saved = SaveSerializer.Serialize(game);
        WorldMap loaded = SaveSerializer.Deserialize(saved).Map;
        Assert.All(Tiles(game.Map), t => Assert.Equal(game.Map.GetBiome(t), loaded.GetBiome(t)));

        JsonNode old = JsonNode.Parse(saved)!;
        old["Map"]!.AsObject().Remove("Biomes");
        Assert.Throws<SaveFormatException>(() => SaveSerializer.Deserialize(old.ToJsonString()));
        old["Version"] = 11;
        WorldMap map = SaveSerializer.Deserialize(old.ToJsonString()).Map;
        Assert.All(Tiles(map), t => Assert.Equal(Biome.Grassland, map.GetBiome(t)));
    }

    /// <summary>The quick check when building has to give the same result as a search across the whole map.</summary>
    [Fact]
    public void BuildingNeverCutsOffAnything()
    {
        var random = new Random(5);
        int built = 0, refused = 0;
        foreach (int seed in new[] { 1, 2, 3, 4 })
        {
            GameState game = GameState.NewGame(WorldGenerator.Generate(seed, 64, 64));
            WorldMap map = game.Map;
            for (int i = 0; i < 400; i++)
            {
                game.Stock[Resource.Wood] = 100;
                var place = new TilePos(map.Start.X + random.Next(-14, 15), map.Start.Y + random.Next(-12, 13));
                PlacementResult result = game.CheckPlacement(StructureKind.Hut, place);
                if (result is not (PlacementResult.Ok or PlacementResult.Unreachable)) continue;

                bool[] before = Reach(map);
                var hut = new Structure(0, StructureKind.Hut, place);
                map.SetOccupied(hut, true);
                bool[] after = Reach(map);
                bool isOpen = Tiles(map).All(t => after[t.Y * map.Width + t.X] || !before[t.Y * map.Width + t.X] || hut.Tiles.Contains(t))
                    && map.Structures.Append(hut).All(s => s.AccessTiles.Any(t => after[t.Y * map.Width + t.X]));
                map.SetOccupied(hut, false);

                if (result == PlacementResult.Ok)
                {
                    // Cut-off free grass without trees and people is allowed, but doors have to stay open.
                    built++;
                    game.TryBuild(StructureKind.Hut, place);
                    Assert.All(map.Structures, s => Assert.Contains(s.AccessTiles, map.IsWalkable));
                }
                else
                {
                    refused++;
                    Assert.False(isOpen);
                }
            }
        }
        Assert.True(built > 40 && refused > 20, $"{built} built, {refused} rejected");
    }

    private static bool[] Reach(WorldMap map) => map.FindConnected(map.Structures.First(s => s.Kind == StructureKind.Campfire).AccessTiles.First(map.IsWalkable), map.IsWalkable);

    private static (WorldMap Map, bool[] Reached) World(int seed) => Worlds.GetOrAdd(seed, s =>
    {
        WorldMap map = WorldGenerator.Generate(s);
        return (map, map.FindConnected(map.Start, map.IsWalkable));
    });

    private static IEnumerable<TilePos> Tiles(WorldMap map) =>
        from y in Enumerable.Range(0, map.Height)
        from x in Enumerable.Range(0, map.Width)
        select new TilePos(x, y);
}
