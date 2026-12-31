using Crownless.Simulation.People;
using Crownless.Simulation.World;

namespace Crownless.Simulation.Combat;

/// <summary>How residents react to danger: hunters, the brave and the leader fight, everyone else runs to the fire.</summary>
internal static class Defense
{
    private static readonly Attack Bow = new(4, 6, 12, 20);
    private static readonly Attack LeaderSword = new(1, 8, 14, 15);
    private static readonly Attack BareHands = new(1, 4, 8, 16);
    private static readonly Attack SoldierSword = new(1, 12, 18, 14);
    private static readonly Attack SoldierBow = new(5, 9, 15, 16);

    /// <summary>What archers defend themselves with when the enemy is right in front of them.</summary>
    private static readonly Attack Dagger = new(1, 4, 8, 18);

    private const int AlarmRange = 5;
    private const int AllyRange = 6;

    /// <summary>Nobody chases an animal further than this, except on orders.</summary>
    private const int ChaseRange = 8;

    /// <summary>Once a fleeing animal is this far away, the fight counts as won.</summary>
    private const int LetsGoRange = 2;

    /// <summary>Below this everyone breaks off the fight, even against the player's order.</summary>
    private const float RetreatBelow = 35f;

    /// <summary>Below this the leader abandons an order and gets to safety.</summary>
    private const float IgnoresOrdersBelow = 60f;

    /// <summary>Before freezing to death the leader returns to the fire even without a victory.</summary>
    private const float FreezingBelow = 20f;

    /// <returns>True if the resident fought this tick and cannot do anything else.</returns>
    public static bool Advance(GameState game, Resident resident)
    {
        if (resident.Activity is Activity.Fighting or Activity.FollowingAttackOrder) return Fight(game, resident);
        if (!game.HasEnemies) return false;
        bool isUnderOrder = resident.Activity is Activity.FollowingOrder or Activity.GoingToTalk;
        if (isUnderOrder && resident.Health >= IgnoresOrdersBelow) return false;
        if (FindThreat(game, resident) is not { } threat) return false;

        if (resident.Activity == Activity.Fleeing)
        {
            // Keep running once on the way. Anyone who cannot get away fights back.
            if (resident.NextTile is not null || Fighting.Distance(threat.Tile, resident.Tile) > 1) return false;
            // People leave anyone alone who does not resist.
            if (threat is not Animal && threat.TargetId != resident.Id) return false;
            StartFight(resident, threat, Activity.Fighting);
        }
        else if (WillFight(game, resident)) StartFight(resident, threat, Activity.Fighting);
        else if (threat is Animal || !Fighting.IsProtected(game, resident.Tile)) Flee(game, resident);
        return false;
    }

    public static void StartFight(Resident resident, Enemy target, Activity activity)
    {
        // A step already started is still completed.
        resident.WaitTicks = 0;
        resident.Task = default;
        resident.Activity = activity;
        resident.TargetId = target.Id;
    }

    private static bool Fight(GameState game, Resident resident)
    {
        Enemy? target = game.FindEnemy(resident.TargetId);
        bool isOrder = resident.Activity == Activity.FollowingAttackOrder;
        bool isGone = target is null || (target.IsLeaving && Fighting.Distance(target.Tile, resident.Tile) > LetsGoRange);
        bool isOver = isGone
            || (isOrder ? ResidentBehavior.IsCold(game, resident, FreezingBelow) : Fighting.Distance(target!.Tile, resident.Tile) > ChaseRange);
        bool mustRetreat = resident.Health < RetreatBelow || (resident.IsWounded && !isOrder);
        if (!isOver && mustRetreat && !IsCornered(game, resident, target!))
        {
            Flee(game, resident);
            return false;
        }
        if (!isOver && Fighting.Pursue(game, resident, target!, GetAttack(game, resident, target!))) return true;
        ResidentBehavior.Release(resident);
        return false;
    }

    private static bool IsCornered(GameState game, Resident resident, Enemy target) =>
        Fighting.Distance(target.Tile, resident.Tile) <= 1 && FleeGoals(game).Contains(resident.Tile);

    private static Enemy? FindThreat(GameState game, Resident resident)
    {
        Enemy? nearest = null;
        int best = AlarmRange + 1;
        bool isProtected = Fighting.IsProtected(game, resident.Tile);
        foreach (Enemy enemy in game.Enemies)
        {
            int distance = Fighting.Distance(enemy.Tile, resident.Tile);
            if (!enemy.IsHunting || distance >= best) continue;
            // Animals do not dare to come near the fire, bandits do.
            if (enemy is Animal && isProtected) continue;
            nearest = enemy;
            best = distance;
        }
        return nearest;
    }

    private static bool WillFight(GameState game, Resident resident)
    {
        if (GetStrength(game, resident) <= 0) return false;
        float allies = game.Residents
            .Where(r => Fighting.Distance(r.Tile, resident.Tile) <= AllyRange)
            .Sum(r => GetStrength(game, r));
        float enemies = game.Enemies
            .Where(a => a.IsHunting && Fighting.Distance(a.Tile, resident.Tile) <= AllyRange)
            .Sum(a => a.Strength);
        return allies >= enemies;
    }

    /// <summary>Fighting strength, 0 for everyone who would rather run.</summary>
    private static float GetStrength(GameState game, Resident resident)
    {
        if (!resident.IsFit || resident.IsChild || resident.Health < Fighting.WoundedBelow) return 0;
        if (resident.IsTrainedSoldier) return 2.5f;
        if (resident.IsLeader || resident.Weapon == Weapon.Bow || IsHunter(game, resident)) return 1.5f;
        return resident.SquadId != 0 || resident.Traits.Contains(Trait.Brave) ? 1 : 0;
    }

    public static Attack GetAttack(GameState game, Resident resident, Creature target)
    {
        if (resident.IsLeader) return LeaderSword;
        if (resident.Weapon == Weapon.Sword) return SoldierSword;
        if (resident.IsTrainedSoldier) return Fighting.Distance(resident.Tile, target.Tile) <= Dagger.Range ? Dagger : SoldierBow;
        return resident.Weapon == Weapon.Bow || IsHunter(game, resident) ? Bow : BareHands;
    }

    public static bool IsHunter(GameState game, Resident resident) =>
        resident.EmployerId is { } id && game.Map.FindStructure(id)?.Kind == StructureKind.HunterLodge;

    private static void Flee(GameState game, Resident resident)
    {
        List<TilePos> places = FleeGoals(game).ToList();
        HashSet<TilePos> taken = game.Residents.Where(r => r != resident).Select(r => r.Destination).ToHashSet();
        List<TilePos> free = places.Where(p => !taken.Contains(p)).ToList();
        if (!Movement.TryRedirect(game, resident, free) && !Movement.TryRedirect(game, resident, places)) return;

        resident.Task = default;
        resident.TargetId = 0;
        resident.Activity = Activity.Fleeing;
        if (resident.NextTile is null) ResidentBehavior.Arrive(game, resident);
    }

    private static IEnumerable<TilePos> FleeGoals(GameState game) =>
        game.Map.Structures.Where(s => s.Kind == StructureKind.Campfire).SelectMany(s => s.AccessTiles);
}
