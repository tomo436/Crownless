using Crownless.Simulation.World;

namespace Crownless.Simulation.Combat;

/// <summary>A blow that has been struck or a shot that has been fired, only for display.</summary>
public sealed record Blow(TilePos From, TilePos To)
{
    /// <summary>Whoever stands next to their enemy strikes instead of shooting.</summary>
    public bool IsArrow => Math.Max(Math.Abs(From.X - To.X), Math.Abs(From.Y - To.Y)) > 1;
}
