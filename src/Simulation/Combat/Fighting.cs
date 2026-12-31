using Crownless.Simulation.Economy;
using Crownless.Simulation.People;
using Crownless.Simulation.World;

namespace Crownless.Simulation.Combat;

/// <summary>Values of an attack.</summary>
/// <param name="Range">Range in tiles, 1 is close combat.</param>
/// <param name="Cooldown">Ticks between two attacks.</param>
internal sealed record Attack(int Range, int MinDamage, int MaxDamage, int Cooldown);

/// <summary>Combat rules that apply equally to residents, animals and bandits.</summary>
internal static class Fighting
{
    /// <summary>Below this a person counts as wounded and can neither work nor fight.</summary>
    public const float WoundedBelow = 50f;

    /// <summary>From here on a wounded person is healthy enough again.</summary>
    public const float RecoveredAbove = 70f;

    /// <summary>No animal attacks this close to the burning fire.</summary>
    private const int FireProtection = 7;

    private const int PackFleesPercent = 50;
    private const float ShieldFactor = 0.6f;

    /// <summary>From this distance the path to the enemy need not be searched again all the time.</summary>
    private const int FarAway = 10;

    // How far someone sidesteps to find their own tile next to the enemy.
    private const int SideStepRange = 2;
    private const int MaxSideSteps = 3;

    public static bool IsProtected(GameState game, TilePos tile) =>
        game.FireBurns && game.Map.Structures.Any(s => s.Kind == StructureKind.Campfire && s.DistanceTo(tile) <= FireProtection);

    public static int Distance(TilePos a, TilePos b) => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));

    /// <summary>Pursues the enemy for one tick and strikes as soon as they are in range.</summary>
    /// <returns>False if there is no path to the enemy.</returns>
    public static bool Pursue(GameState game, Creature attacker, Creature victim, Attack attack)
    {
        if (attacker.AttackCooldown > 0) attacker.AttackCooldown--;
        if (attacker.NextTile is not null && !Movement.Advance(attacker)) return true;

        int distance = Distance(attacker.Tile, victim.Tile);
        attacker.Path.Clear();
        if (distance > attack.Range) return Approach(game, attacker, victim.Tile, distance);
        if (TryStepAside(game, attacker, victim.Tile, attack.Range)) return true;
        if (attacker.AttackCooldown > 0) return true;

        attacker.AttackCooldown = attack.Cooldown;
        game.AddBlow(attacker.Tile, victim.Tile);
        Hit(game, attacker, victim, game.Random.Next(attack.MinDamage, attack.MaxDamage + 1));
        return true;
    }

    /// <summary>In combat everyone has their own tile. Latecomers sidestep, and enemies make way for residents.</summary>
    private static bool TryStepAside(GameState game, Creature attacker, TilePos victim, int range)
    {
        List<Creature> fighters = [.. game.Residents.Where(r => r.Activity is Activity.Fighting or Activity.FollowingAttackOrder)];
        List<Creature> others = [.. fighters, .. game.Enemies];
        others.Remove(attacker);
        // Anyone already leaving clears the tile on their own.
        bool isCrowded = (attacker.Tile == victim && attacker is Enemy)
            || others.Exists(o => o.Destination == attacker.Tile && (o is Enemy == attacker is Enemy ? o.Id < attacker.Id : attacker is Enemy || o.TargetId == 0));
        if (!isCrowded) return false;

        // Nearby tiles first, so that nobody runs around the enemy needlessly.
        for (int distance = 1; distance <= SideStepRange; distance++)
        {
            for (int dy = -distance; dy <= distance; dy++)
            {
                for (int dx = -distance; dx <= distance; dx++)
                {
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != distance) continue;
                    var tile = new TilePos(attacker.Tile.X + dx, attacker.Tile.Y + dy);
                    if (tile == victim || Distance(tile, victim) > range || others.Exists(o => o.Destination == tile)) continue;
                    // Uses the pathfinder so that it does not slip through the corner of a house.
                    if (game.Pathfinder.FindPath(attacker.Tile, [tile]) is not { Count: > 0 and <= MaxSideSteps } path) continue;
                    foreach (TilePos step in path) attacker.Path.Enqueue(step);
                    Movement.BeginStep(game.Map, attacker);
                    return true;
                }
            }
        }
        return false;
    }

    // Only part of the path, because the enemy will have moved by then. The closer, the more often it is searched again.
    private static bool Approach(GameState game, Creature attacker, TilePos target, int distance)
    {
        bool isFar = distance > FarAway;
        if (isFar && game.Pathfinder.IsBusy) return true;
        if (game.Pathfinder.FindPath(attacker.Tile, [target]) is not { Count: > 0 } path) return false;
        foreach (TilePos tile in path.Take(isFar ? distance / 2 : Math.Max(1, distance / 3))) attacker.Path.Enqueue(tile);
        Movement.BeginStep(game.Map, attacker);
        return true;
    }

    /// <param name="attacker">Whoever is attacked fights back against them.</param>
    public static void Hit(GameState game, Creature attacker, Creature victim, int damage)
    {
        // Swordsmen absorb part of the damage with shield and armour.
        if (victim is Resident { Weapon: Weapon.Sword } or Defender { Weapon: Weapon.Sword }) damage = Math.Max(1, (int)(damage * ShieldFactor));
        victim.Health = Math.Max(0, victim.Health - damage);
        if (victim is Animal animal) HitAnimal(game, attacker, animal);
        else if (victim is Bandit bandit) BanditBehavior.TakeHit(game, attacker, bandit);
        else if (victim is Defender defender) BattleBehavior.TakeHit(game, attacker, defender);
        else if (victim is Resident resident) HitResident(game, attacker, resident);
    }

    private static void HitAnimal(GameState game, Creature attacker, Animal animal)
    {
        // Anyone attacked fights back, even if they had no target yet.
        if (animal.TargetId == 0) animal.TargetId = attacker.Id;
        if (animal.Health > 0)
        {
            if (animal.Health < animal.MaxHealth * AnimalInfo.Get(animal.Kind).FleesBelow) AnimalBehavior.Leave(game, animal);
            return;
        }

        game.RemoveAnimal(animal);
        if (attacker is Resident hunter)
        {
            game.AddNews(new AnimalKilled(animal.Kind, hunter.Name));
            hunter.Carrying ??= new Goods(Resource.Meat, AnimalInfo.Get(animal.Kind).Meat);
        }
        if (animal.Kind != AnimalKind.Wolf) return;
        foreach (Animal other in game.Animals.Where(a => a.Kind == AnimalKind.Wolf).ToList())
        {
            if (game.Random.Next(100) < PackFleesPercent) AnimalBehavior.Leave(game, other);
        }
    }

    // The dead are buried in the next tick together with those who starved or froze.
    private static void HitResident(GameState game, Creature attacker, Resident resident)
    {
        bool isNewlyWounded = !resident.IsWounded && resident.Health < WoundedBelow;
        if (attacker is Defender && isNewlyWounded && BattleBehavior.IsFatal(game)) resident.Health = 0;
        if (resident.Health <= 0)
        {
            resident.KilledBy = attacker switch { Bandit => DeathCause.Bandit, Defender => DeathCause.Battle, _ => DeathCause.WildAnimal };
            // The whole pack is satisfied with one kill.
            if (attacker is Animal { Kind: AnimalKind.Wolf })
            {
                foreach (Animal wolf in game.Animals.Where(a => a.Kind == AnimalKind.Wolf).ToList()) AnimalBehavior.Leave(game, wolf);
            }
            return;
        }
        if (!isNewlyWounded) return;
        // Stays down until the battle is decided.
        if (attacker is Defender && resident.CampaignId != 0) Movement.KeepOnlyCurrentStep(resident);
        Wound(game, resident);
    }

    /// <summary>Can neither fight nor work until recovered.</summary>
    public static void Wound(GameState game, Resident resident)
    {
        resident.IsWounded = true;
        SquadBehavior.Lose(game, resident);
        if (resident.Soldier == SoldierKind.None) resident.EmployerId = null;
        game.AddNews(new ResidentWounded(resident.Name));
    }
}
