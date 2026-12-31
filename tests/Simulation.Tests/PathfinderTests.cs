using Crownless.Simulation.World;
using Xunit;

namespace Crownless.Simulation.Tests;

public class PathfinderTests
{
    [Fact]
    public void WalksStraightOverOpenGround()
    {
        List<TilePos>? path = Find("S...G");
        Assert.Equal([new(1, 0), new(2, 0), new(3, 0), new(4, 0)], path);
    }

    [Fact]
    public void WalksAroundWater()
    {
        List<TilePos> path = Find(
            "S~..",
            ".~..",
            "...G")!;
        Assert.DoesNotContain(new TilePos(1, 0), path);
        Assert.DoesNotContain(new TilePos(1, 1), path);
        Assert.Equal(new TilePos(3, 2), path[^1]);
    }

    [Fact]
    public void DoesNotSlipThroughCorners() =>
        Assert.Null(Find(
            "S~",
            "~G"));

    [Fact]
    public void PrefersWalkingAroundTrees()
    {
        List<TilePos> path = Find(
            ".....",
            "ST.TG",
            ".....")!;
        Assert.DoesNotContain(new TilePos(1, 1), path);
        Assert.DoesNotContain(new TilePos(3, 1), path);
    }

    [Fact]
    public void CanCrossForestIfNecessary() => Assert.Equal(4, Find("STTTG")!.Count);

    [Fact]
    public void ChoosesNearestOfSeveralGoals() => Assert.Equal([new(0, 0)], Find("GS...G"));

    [Fact]
    public void HandlesUnreachableAndTrivialGoals()
    {
        Assert.Null(Find("S.~.G"));
        var map = Map(["..."], out _, out _);
        Assert.Null(new Pathfinder(map).FindPath(new(0, 0), []));
        Assert.Null(new Pathfinder(map).FindPath(new(0, 0), [new(99, 0)]));
        Assert.Empty(new Pathfinder(map).FindPath(new(1, 0), [new(1, 0)])!);
    }

    [Fact]
    public void FindsTheFastestPathOnRandomMaps()
    {
        var random = new Random(5);
        for (int round = 0; round < 300; round++)
        {
            var map = new WorldMap(12, 12, 0);
            for (int y = 0; y < 12; y++)
            {
                for (int x = 0; x < 12; x++)
                {
                    int roll = random.Next(10);
                    map.SetTerrain(x, y, roll < 3 ? Terrain.ShallowWater : roll < 5 ? Terrain.Path : roll < 7 ? Terrain.ForestFloor : Terrain.Grass);
                    map.SetTree(x, y, roll == 6);
                }
            }
            var start = new TilePos(0, 0);
            map.SetTerrain(0, 0, Terrain.Grass);
            TilePos[] goals = [new(random.Next(12), random.Next(12)), new(random.Next(12), random.Next(12))];

            int? expected = goals.Select(g => CheapestCost(map, start, g)).Min();
            List<TilePos>? path = new Pathfinder(map).FindPath(start, goals);

            Assert.Equal(expected, path is null ? null : Cost(map, start, path));
        }
    }

    private static int Cost(WorldMap map, TilePos start, List<TilePos> path)
    {
        int cost = 0;
        TilePos from = start;
        foreach (TilePos to in path)
        {
            Assert.True(map.IsWalkable(to));
            Assert.Equal(1, Math.Max(Math.Abs(to.X - from.X), Math.Abs(to.Y - from.Y)));
            cost += Pathfinder.StepTicks(map, to, to.X != from.X && to.Y != from.Y);
            from = to;
        }
        return cost;
    }

    // Deliberately a completely different, simple method: improve until nothing changes any more.
    private static int? CheapestCost(WorldMap map, TilePos start, TilePos goal)
    {
        if (!map.IsWalkable(goal)) return null;
        var cost = new Dictionary<TilePos, int> { [start] = 0 };
        for (bool changed = true; changed;)
        {
            changed = false;
            foreach ((TilePos from, int soFar) in cost.ToList())
            {
                for (int dy = -1; dy <= 1; dy++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        var to = new TilePos(from.X + dx, from.Y + dy);
                        if ((dx, dy) == (0, 0) || !map.IsWalkable(to)) continue;
                        if (!map.IsWalkable(from.X + dx, from.Y) || !map.IsWalkable(from.X, from.Y + dy)) continue;
                        int total = soFar + Pathfinder.StepTicks(map, to, dx != 0 && dy != 0);
                        if (cost.TryGetValue(to, out int known) && known <= total) continue;
                        cost[to] = total;
                        changed = true;
                    }
                }
            }
        }
        return cost.TryGetValue(goal, out int best) ? best : null;
    }

    private static List<TilePos>? Find(params string[] rows)
    {
        WorldMap map = Map(rows, out TilePos start, out List<TilePos> goals);
        return new Pathfinder(map).FindPath(start, goals);
    }

    private static WorldMap Map(string[] rows, out TilePos start, out List<TilePos> goals)
    {
        var map = new WorldMap(rows[0].Length, rows.Length, 0);
        start = default;
        goals = [];
        for (int y = 0; y < map.Height; y++)
        {
            for (int x = 0; x < map.Width; x++)
            {
                char c = rows[y][x];
                map.SetTerrain(x, y, c == '~' ? Terrain.ShallowWater : Terrain.Grass);
                map.SetTree(x, y, c == 'T');
                if (c == 'S') start = new TilePos(x, y);
                if (c == 'G') goals.Add(new TilePos(x, y));
            }
        }
        return map;
    }
}
