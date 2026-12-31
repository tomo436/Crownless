using Crownless.Simulation.People;
using Crownless.Simulation.World;

namespace Crownless.Simulation.Combat;

/// <summary>Watchtowers shoot at everyone who attacks the village. All numbers are starting values open to balancing.</summary>
internal static class WatchtowerBehavior
{
    /// <summary>Range in tiles, further than any archer.</summary>
    public const int Range = 9;

    private const int TicksBetweenShots = 70;
    private const int MinDamage = 7;
    private const int MaxDamage = 13;

    /// <summary>The residents take turns on the tower, so somebody has to be this close.</summary>
    private const int WatchRange = 20;

    public static void Update(GameState game)
    {
        if (!game.HasEnemies) return;
        foreach (Structure tower in game.Map.Structures.Where(s => s is { Kind: StructureKind.Watchtower, IsBuilt: true }).ToList())
        {
            // Not all towers at the same moment.
            if ((game.Date.Tick + tower.Id * 7) % TicksBetweenShots == 0) Shoot(game, tower);
        }
    }

    /// <summary>Shoots at the nearest attacker within range, if there is one.</summary>
    public static void Shoot(GameState game, Structure tower)
    {
        Enemy? target = game.Enemies.Where(e => e.IsHunting && !e.IsLeaving && tower.DistanceTo(e.Tile) <= Range).OrderBy(e => tower.DistanceTo(e.Tile)).ThenBy(e => e.Id).FirstOrDefault();
        if (target is null || FindWatch(game, tower) is not { } watch) return;
        game.AddBlow(tower.Position, target.Tile);
        Fighting.Hit(game, watch, target, game.Random.Next(MinDamage, MaxDamage + 1));
    }

    private static Resident? FindWatch(GameState game, Structure tower) => game.Residents
        .Where(r => r is { IsChild: false, IsFit: true, IsTravelling: false } && tower.DistanceTo(r.Tile) <= WatchRange)
        .OrderBy(r => tower.DistanceTo(r.Tile)).ThenBy(r => r.Id).FirstOrDefault();
}
