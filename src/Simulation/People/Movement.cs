using Crownless.Simulation.World;

namespace Crownless.Simulation.People;

/// <summary>Sends people and animals off and moves them tile by tile.</summary>
internal static class Movement
{
    /// <summary>Starts the path to the nearest reachable goal. If already there, the path is empty.</summary>
    public static bool TryStart(GameState game, Creature creature, IReadOnlyCollection<TilePos> goals)
    {
        if (game.Pathfinder.FindPath(creature.Tile, goals) is not { } path) return false;

        creature.WaitTicks = 0;
        foreach (TilePos tile in path) creature.Path.Enqueue(tile);
        if (path.Count > 0) BeginStep(game.Map, creature);
        return true;
    }

    /// <summary>Like <see cref="TryStart"/>, but completes a step already started so that nobody jumps back.</summary>
    public static bool TryRedirect(GameState game, Creature creature, IReadOnlyCollection<TilePos> goals)
    {
        if (creature.NextTile is not { } next) return TryStart(game, creature, goals);
        if (game.Pathfinder.FindPath(next, goals) is not { } path) return false;

        creature.Path.Clear();
        creature.Path.Enqueue(next);
        foreach (TilePos tile in path) creature.Path.Enqueue(tile);
        return true;
    }

    /// <returns>True as soon as a new tile is reached.</returns>
    public static bool Advance(Creature creature)
    {
        creature.StepElapsed++;
        if (creature.StepElapsed < creature.StepDuration) return false;

        creature.Tile = creature.Path.Dequeue();
        creature.StepElapsed = 0;
        creature.StepDuration = 0;
        return true;
    }

    /// <summary>Forgets the rest of the path but still completes the step already started.</summary>
    public static void KeepOnlyCurrentStep(Creature creature)
    {
        if (creature.NextTile is not { } next) return;
        creature.Path.Clear();
        if (creature.StepDuration > 0) creature.Path.Enqueue(next);
    }

    public static void BeginStep(WorldMap map, Creature creature)
    {
        TilePos next = creature.Path.Peek();
        creature.StepElapsed = 0;
        creature.StepDuration = Math.Max(1, (int)(creature.Pace * Pathfinder.StepTicks(map, next, next.X != creature.Tile.X && next.Y != creature.Tile.Y)));
    }
}
