using Crownless.Simulation.Combat;
using Crownless.Simulation.World;

namespace Crownless.Simulation.People;

/// <summary>Leads caravans, campaigns and armies along a stored route, because searching long distances is expensive.</summary>
internal static class RouteWalk
{
    private const int RetryTicks = 50;

    /// <summary>
    /// Continues along the stored route up to position <paramref name="goal"/>. It is only searched again if it has been built over.
    /// </summary>
    /// <param name="nearRoute">Anyone at most this far beside the route returns to it instead of searching for a new one.</param>
    /// <param name="findGoals">Goals for a new route.</param>
    public static void GoOn(GameState game, Creature member, IReadOnlyList<TilePos> route, int goal, int nearRoute, Func<List<TilePos>> findGoals)
    {
        int nearest = Enumerable.Range(0, route.Count).MinBy(i => Fighting.Distance(route[i], member.Tile));
        int step = Math.Sign(goal - nearest), count = Math.Abs(goal - nearest);
        List<TilePos> rest = Enumerable.Range(0, count + 1).Select(i => route[nearest + i * step]).ToList();
        if (rest.All(game.Map.IsWalkable))
        {
            if (route[nearest] == member.Tile)
            {
                foreach (TilePos tile in rest.Skip(1)) member.Path.Enqueue(tile);
                if (count > 0) Movement.BeginStep(game.Map, member);
                return;
            }
            if (Fighting.Distance(route[nearest], member.Tile) <= nearRoute && Movement.TryStart(game, member, [route[nearest]])) return;
        }
        if (game.Pathfinder.IsBusy) return;
        if (!Movement.TryStart(game, member, findGoals())) member.WaitTicks = RetryTicks;
    }
}
