using Crownless.Simulation.World;

namespace Crownless.Simulation;

/// <summary>People who walk in a column along a route. Only the front of it is known, they are counted and not simulated individually.</summary>
public abstract class Column
{
    public IReadOnlyList<TilePos> Route { get; internal set; } = [];

    /// <summary>How far the front of the column has come along the route.</summary>
    public int Step { get; internal set; }

    /// <summary>Ticks since the last step.</summary>
    public int StepElapsed { get; internal set; }

    /// <summary>Everyone walks back to where they came from.</summary>
    public bool IsReturning { get; internal set; }

    public abstract int Size { get; }

    /// <summary>The position the front of the column is walking to.</summary>
    public int NextStep => Math.Clamp(Step + (IsReturning ? -1 : 1), 0, Route.Count - 1);

    /// <summary>Where the front of the column is.</summary>
    public TilePos Tile => Route[Step];
}

/// <summary>Moves columns tile by tile.</summary>
internal static class ColumnWalk
{
    public enum Result
    {
        Walking,
        Arrived,
        /// <summary>There is no way through any more.</summary>
        Blocked,
    }

    /// <summary>Once per tick.</summary>
    public static Result Advance(GameState game, Column column)
    {
        if (column.Step == column.NextStep) return Result.Arrived;
        if (!game.Map.IsWalkable(column.Route[column.NextStep]) && !TryFindDetour(game, column)) return Result.Blocked;
        if (++column.StepElapsed < GetStepDuration(game, column)) return Result.Walking;
        column.Step = column.NextStep;
        column.StepElapsed = 0;
        return Result.Walking;
    }

    /// <summary>Duration of the step to the next tile in ticks.</summary>
    public static int GetStepDuration(GameState game, Column column) => CountTicks(game, column.Route, column.Step, column.NextStep);

    /// <summary>Ticks until the front of the column has arrived.</summary>
    public static int GetTicksLeft(GameState game, Column column) =>
        Math.Max(0, CountTicks(game, column.Route, column.Step, column.IsReturning ? 0 : column.Route.Count - 1) - column.StepElapsed);

    /// <summary>Duration of a whole route in ticks.</summary>
    public static int CountTicks(GameState game, IReadOnlyList<TilePos> route) => CountTicks(game, route, 0, route.Count - 1);

    /// <summary>Someone has built on the route.</summary>
    private static bool TryFindDetour(GameState game, Column column)
    {
        TilePos goal = column.IsReturning ? column.Route[0] : column.Route[^1];
        if (game.Pathfinder.FindPath(column.Tile, [goal]) is not { Count: > 0 } path) return false;
        if (column.IsReturning)
        {
            column.Route = [.. Enumerable.Reverse(path), column.Tile];
            column.Step = column.Route.Count - 1;
        }
        else column.Route = [.. column.Route.Take(column.Step + 1), .. path];
        column.StepElapsed = 0;
        return true;
    }

    private static int CountTicks(GameState game, IReadOnlyList<TilePos> route, int from, int to)
    {
        int ticks = 0, step = Math.Sign(to - from);
        for (int i = from; i != to; i += step)
        {
            TilePos a = route[i], b = route[i + step];
            ticks += Pathfinder.StepTicks(game.Map, b, a.X != b.X && a.Y != b.Y);
        }
        return ticks;
    }
}
