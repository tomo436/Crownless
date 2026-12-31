using Crownless.Simulation.Economy;
using Crownless.Simulation.People;
using Crownless.Simulation.Time;
using Crownless.Simulation.World;

namespace Crownless.Simulation.Combat;

// The order is stored in save games. Add new entries only at the end.
public enum SoldierKind : byte
{
    /// <summary>Not a soldier.</summary>
    None,
    /// <summary>Tough in close combat.</summary>
    Swordsman,
    /// <summary>Hits from a distance but defends poorly in close combat.</summary>
    Archer,
}

/// <summary>Why nobody can be trained right now.</summary>
public enum RecruitProblem
{
    None,
    NotBuilt,
    /// <summary>All places in the barracks are taken.</summary>
    Full,
    NoWeapon,
    /// <summary>Nobody is healthy and free.</summary>
    NoOne,
}

/// <summary>Trains professional soldiers, equips them and assigns them to standing squads.</summary>
internal static class Barracks
{
    /// <summary>Number of ticks a recruit has to train in front of the barracks.</summary>
    public const int TrainingTicks = 3 * GameDate.TicksPerDay;

    public const int DrillTicks = 50;

    public const int DailyPay = 1;

    public static RecruitProblem GetProblem(GameState game, Structure barracks, SoldierKind kind)
    {
        if (!barracks.IsBuilt) return RecruitProblem.NotBuilt;
        if (SoldiersOf(game, barracks).Count() >= barracks.Info.SoldierPlaces) return RecruitProblem.Full;
        if (game.Stock[WeaponOf(kind)] == 0) return RecruitProblem.NoWeapon;
        return FindCandidate(game, barracks) is null ? RecruitProblem.NoOne : RecruitProblem.None;
    }

    /// <summary>Takes the weapon from storage and starts training the most suitable resident.</summary>
    public static RecruitProblem Recruit(GameState game, Structure barracks, SoldierKind kind)
    {
        RecruitProblem problem = GetProblem(game, barracks, kind);
        if (problem != RecruitProblem.None) return problem;

        Resident recruit = FindCandidate(game, barracks)!;
        game.Stock[WeaponOf(kind)]--;
        ResidentBehavior.Release(recruit);
        recruit.Soldier = kind;
        recruit.Training = 0;
        recruit.EmployerId = barracks.Id;
        return problem;
    }

    /// <summary>Turns a soldier back into an ordinary resident. The weapon returns to storage.</summary>
    public static void Discharge(GameState game, Resident soldier)
    {
        if (soldier.Soldier == SoldierKind.None) return;
        game.Stock[WeaponOf(soldier.Soldier)]++;
        soldier.Soldier = SoldierKind.None;
        soldier.IsPaid = false;
        soldier.Training = 0;
        soldier.EmployerId = null;
        Squad? squad = game.FindSquad(soldier.SquadId);
        SquadBehavior.Remove(soldier);
        // Immediately and not in the next tick, otherwise the list would show an empty squad while paused.
        if (squad is not null && !SquadBehavior.MembersOf(game, squad).Any()) game.RemoveSquad(squad);
    }

    /// <summary>One gold for every soldier and recruit each morning. Anyone left unpaid eats double that day.</summary>
    public static void PaySoldiers(GameState game)
    {
        foreach (Resident soldier in game.Residents.Where(r => r.Soldier != SoldierKind.None))
        {
            soldier.IsPaid = game.PaysSoldiers && game.Stock.TryTake(new Goods(Resource.Gold, DailyPay));
        }
    }

    /// <summary>Puts trained and recovered soldiers into a squad.</summary>
    public static void Update(GameState game)
    {
        foreach (Resident soldier in game.Residents)
        {
            if (!soldier.IsTrainedSoldier || soldier.IsWounded || soldier.SquadId != 0 || soldier.CaravanId != 0 || soldier.CampaignId != 0) continue;
            if (game.Map.FindStructure(soldier.EmployerId ?? 0) is { } barracks) SquadBehavior.JoinSoldiers(game, soldier, barracks);
        }
    }

    public static bool TryTrain(GameState game, Resident recruit)
    {
        if (recruit.Soldier == SoldierKind.None || recruit.IsTrainedSoldier) return false;
        if (game.Map.FindStructure(recruit.EmployerId ?? 0) is not { } barracks) return false;

        HashSet<TilePos> taken = game.Residents.Where(r => r != recruit).Select(r => r.Destination).ToHashSet();
        List<TilePos> places = barracks.SurroundingTiles.ToList();
        return ResidentBehavior.TryWalk(game, recruit, places.Where(t => !taken.Contains(t)).ToList(), Activity.GoingToTrain)
            || ResidentBehavior.TryWalk(game, recruit, places, Activity.GoingToTrain);
    }

    public static void CompleteDrill(GameState game, Resident recruit)
    {
        if (recruit.Soldier == SoldierKind.None || recruit.IsTrainedSoldier) return;
        recruit.Training = Math.Min(recruit.Training + DrillTicks, TrainingTicks);
        if (!recruit.IsTrainedSoldier) return;
        recruit.Weapon = recruit.Soldier == SoldierKind.Archer ? Weapon.Bow : Weapon.Sword;
        game.AddNews(new SoldierTrained(recruit.Name, recruit.IsFemale, recruit.Soldier));
    }

    public static IEnumerable<Resident> SoldiersOf(GameState game, Structure barracks) =>
        game.Residents.Where(r => r.Soldier != SoldierKind.None && r.EmployerId == barracks.Id);

    public static Resource WeaponOf(SoldierKind kind) => kind switch
    {
        SoldierKind.Swordsman => Resource.Swords,
        SoldierKind.Archer => Resource.Bows,
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    /// <summary>The brave first, the sickly last, and preferably someone without a job. The successor is spared.</summary>
    private static Resident? FindCandidate(GameState game, Structure barracks) => game.Residents
        .Where(r => r is { IsLeader: false, IsWounded: false, Soldier: SoldierKind.None, SquadId: 0, CaravanId: 0, CampaignId: 0, IsLevy: false }
            && r != game.Successor && r.Health >= Fighting.WoundedBelow)
        .OrderByDescending(r => r.Traits.Contains(Trait.Brave))
        .ThenBy(r => r.Traits.Contains(Trait.Sickly))
        .ThenBy(r => r.EmployerId is not null)
        .ThenBy(r => barracks.DistanceTo(r.Tile))
        .ThenBy(r => r.Id)
        .FirstOrDefault();
}
