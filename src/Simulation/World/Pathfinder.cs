namespace Crownless.Simulation.World;

/// <summary>Finds the fastest path across the map (A*).</summary>
public sealed class Pathfinder
{
    // Fastest possible step, needed to estimate the remaining time.
    private const int MinStraight = WorldMap.PathStep;
    private const int MinDiagonal = 6;

    private const int MaxVisitsPerTick = 6000;

    private static readonly (int X, int Y)[] Directions =
        [(0, -1), (1, 0), (0, 1), (-1, 0), (1, -1), (1, 1), (-1, 1), (-1, -1)];

    private readonly WorldMap _map;
    private readonly int[] _cost;
    private readonly int[] _cameFrom;
    private readonly int[] _visitedIn;
    private readonly PriorityQueue<int, long> _open = new();
    private int _search;
    private int _visitedThisTick;

    public Pathfinder(WorldMap map)
    {
        _map = map;
        _cost = new int[map.Width * map.Height];
        _cameFrom = new int[map.Width * map.Height];
        _visitedIn = new int[map.Width * map.Height];
    }

    /// <summary>Duration of a step onto a walkable tile in ticks.</summary>
    public static int StepTicks(WorldMap map, TilePos to, bool diagonal) => Lengthen(map.GetStepTicks(to.X, to.Y), diagonal);

    private static int Lengthen(int straight, bool diagonal) => diagonal ? (straight * 7 + 4) / 5 : straight;

    /// <summary>
    /// A lot has already been searched in this tick. Anyone not in a hurry then waits a tick, so that the game stays
    /// smooth even with hundreds of fighters.
    /// </summary>
    internal bool IsBusy => _visitedThisTick >= MaxVisitsPerTick;

    internal void StartTick() => _visitedThisTick = 0;

    /// <returns>The path to the goal that can be reached fastest, without the start tile, or null if none is reachable.</returns>
    public List<TilePos>? FindPath(TilePos start, IReadOnlyCollection<TilePos> goals)
    {
        List<TilePos> reachable = goals.Where(_map.IsWalkable).ToList();
        if (reachable.Count == 0) return null;
        if (reachable.Contains(start)) return [];

        int left = reachable.Min(g => g.X), right = reachable.Max(g => g.X);
        int top = reachable.Min(g => g.Y), bottom = reachable.Max(g => g.Y);
        HashSet<int> goalIndexes = reachable.Select(Index).ToHashSet();

        _search++;
        _open.Clear();
        Visit(Index(start), cost: 0, from: -1, Estimate(start.X, start.Y));

        ReadOnlySpan<byte> steps = _map.StepTicks;
        int width = _map.Width, height = _map.Height;
        while (_open.TryDequeue(out int current, out long priority))
        {
            int x = current % width, y = current / width;
            if (priority >> 32 > _cost[current] + Estimate(x, y)) continue; // Outdated entry
            _visitedThisTick++;
            if (goalIndexes.Contains(current)) return BuildPath(current);

            foreach ((int dx, int dy) in Directions)
            {
                int nextX = x + dx, nextY = y + dy;
                if ((uint)nextX >= (uint)width || (uint)nextY >= (uint)height) continue;
                int index = nextY * width + nextX;
                int straight = steps[index];
                if (straight == 0) continue;
                bool diagonal = dx != 0 && dy != 0;
                // Do not slip through the corner between two obstacles.
                if (diagonal && (steps[y * width + nextX] == 0 || steps[nextY * width + x] == 0)) continue;

                int cost = _cost[current] + Lengthen(straight, diagonal);
                if (_visitedIn[index] != _search || cost < _cost[index]) Visit(index, cost, current, Estimate(nextX, nextY));
            }
        }
        return null;

        int Estimate(int x, int y)
        {
            int dx = Math.Max(Math.Max(left - x, x - right), 0);
            int dy = Math.Max(Math.Max(top - y, y - bottom), 0);
            return MinDiagonal * Math.Min(dx, dy) + MinStraight * Math.Abs(dx - dy);
        }
    }

    private void Visit(int index, int cost, int from, int estimate)
    {
        _visitedIn[index] = _search;
        _cost[index] = cost;
        _cameFrom[index] = from;
        // Tile number as second criterion, so that equally good paths are always decided in the same way.
        _open.Enqueue(index, ((long)(cost + estimate) << 32) | (uint)index);
    }

    private List<TilePos> BuildPath(int goal)
    {
        var path = new List<TilePos>();
        for (int i = goal; _cameFrom[i] >= 0; i = _cameFrom[i]) path.Add(new TilePos(i % _map.Width, i / _map.Width));
        path.Reverse();
        return path;
    }

    private int Index(TilePos tile) => tile.Y * _map.Width + tile.X;
}
