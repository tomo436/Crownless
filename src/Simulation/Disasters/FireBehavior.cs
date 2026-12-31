using Crownless.Simulation.Combat;
using Crownless.Simulation.People;
using Crownless.Simulation.Time;
using Crownless.Simulation.World;

namespace Crownless.Simulation.Disasters;

/// <summary>Burning buildings: how a fire starts, spreads, is put out or destroys a building. All numbers are starting values open to balancing.</summary>
internal static class FireBehavior
{
    private const int FirstYear = 2;

    // Outbreak per building and day, in hundred thousandths
    private const int BaseChance = 25;
    private const int WorkshopFactor = 3;
    private const int SummerFactor = 2;
    private const int DroughtFactor = 2;

    // Strength from 0 to 100
    public const float MaxFire = 100f;
    private const float StartFire = 25f;
    private const float GrowthPerTick = 0.12f;

    /// <summary>At full strength a building burns down within this many ticks.</summary>
    private const int TicksToBurnDown = 350;

    /// <summary>From this strength on sparks fly.</summary>
    private const float SpreadsAbove = 60f;
    private const int SpreadRange = 2;
    private const int TicksBetweenSparks = 50;
    private const int SparkPercent = 20;

    // Fighting the fire
    private const float WaterPerStep = 14f;

    /// <summary>With a well this close everyone has water at hand.</summary>
    public const int WellRange = 14;
    private const int WellFactor = 2;

    /// <summary>More people would only get in each other's way.</summary>
    private const int MaxHelpers = 10;

    public static void StartDay(GameState game)
    {
        if (!game.HasDisasters || game.Date.Year < FirstYear) return;
        foreach (Structure structure in game.Map.Structures.Where(s => CanBurn(game, s) && !s.IsBurning).ToList())
        {
            if (game.Fate.Next(100_000) >= GetOutbreakChance(game, structure)) continue;
            Ignite(game, structure);
            return;
        }
    }

    /// <summary>In hundred thousandths per day.</summary>
    public static int GetOutbreakChance(GameState game, Structure structure)
    {
        int chance = BaseChance;
        if (structure.Kind is StructureKind.CharcoalKiln or StructureKind.Bakery or StructureKind.Smithy) chance *= WorkshopFactor;
        if (game.Date.Season == Season.Summer) chance *= SummerFactor;
        if (game.IsDrought) chance *= DroughtFactor;
        return chance;
    }

    /// <summary>Stone walls and holes in the ground do not burn, and the village always keeps one storage.</summary>
    public static bool CanBurn(GameState game, Structure structure) => structure.IsBuilt
        && structure.Info.WoodCost > 0
        && structure.Kind is not (StructureKind.Campfire or StructureKind.Well or StructureKind.Quarry or StructureKind.Mine or StructureKind.Barracks
            or StructureKind.Townhouse or StructureKind.Chapel or StructureKind.Watchtower)
        && (structure.Kind != StructureKind.Storage || game.Map.Structures.Count(s => s.Kind == StructureKind.Storage && s.IsBuilt) > 1);

    /// <summary>Everyone at home drops what they are doing and hurries to help.</summary>
    public static void Ignite(GameState game, Structure structure)
    {
        structure.Fire = StartFire;
        game.AddNews(new FireBrokeOut(structure.Id, structure.Kind));
        foreach (Resident resident in game.Residents.Where(CanHelp)
            .Where(r => r.Activity is Activity.Idle or Activity.Strolling or Activity.GoingToWork or Activity.Working or Activity.Training or Activity.GoingToTrain)
            .OrderBy(r => structure.DistanceTo(r.Tile)).ThenBy(r => r.Id).Take(MaxHelpers).ToList()) ResidentBehavior.Release(resident);
    }

    public static void Update(GameState game)
    {
        // Almost always nothing burns.
        if (!game.Map.Structures.Any(s => s.IsBurning)) return;
        foreach (Structure structure in game.Map.Structures.Where(s => s.IsBurning).ToList())
        {
            structure.Fire = Math.Min(MaxFire, structure.Fire + GrowthPerTick);
            structure.Damage += structure.Fire / MaxFire / TicksToBurnDown;
            if (structure.Damage >= 1)
            {
                BurnDown(game, structure);
                continue;
            }
            if (structure.Fire < SpreadsAbove || game.Date.Tick % TicksBetweenSparks != 0) continue;
            foreach (Structure near in game.Map.Structures.Where(s => !s.IsBurning && CanBurn(game, s) && s.Tiles.Any(t => structure.DistanceTo(t) <= SpreadRange)).ToList())
            {
                if (game.Fate.Next(100) < SparkPercent) Ignite(game, near);
            }
        }
    }

    /// <summary>Sends someone with a bucket to the nearest burning building.</summary>
    public static bool TryFight(GameState game, Resident resident)
    {
        if (!CanHelp(resident) || !game.Map.Structures.Any(s => s.IsBurning)) return false;
        foreach (Structure structure in game.Map.Structures.Where(s => s.IsBurning).OrderBy(s => s.DistanceTo(resident.Tile)))
        {
            HashSet<TilePos> taken = game.Residents.Where(r => r != resident && r.Task.Kind == TaskKind.Extinguish && r.Task.StructureId == structure.Id).Select(r => r.Destination).ToHashSet();
            if (taken.Count >= MaxHelpers) continue;
            List<TilePos> free = structure.SurroundingTiles.Where(t => !taken.Contains(t)).ToList();
            if (ResidentBehavior.TryWalk(game, resident, free, Activity.GoingToWork, new WorkTask(TaskKind.Extinguish, structure.Id, structure.Position))) return true;
        }
        return false;
    }

    public static void Extinguish(GameState game, Structure structure)
    {
        if (!structure.IsBurning) return;
        structure.Fire = Math.Max(0, structure.Fire - WaterPerStep * (HasWell(game, structure.Position, WellRange) ? WellFactor : 1));
        if (structure.IsBurning) return;
        structure.Damage = 0;
        game.AddNews(new FireExtinguished(structure.Kind));
    }

    public static bool HasWell(GameState game, TilePos tile, int range) =>
        game.Map.Structures.Any(s => s is { Kind: StructureKind.Well, IsBuilt: true } && s.DistanceTo(tile) <= range);

    private static void BurnDown(GameState game, Structure structure)
    {
        Construction.Remove(game, structure);
        game.AddNews(new BuildingBurnedDown(structure.Kind));
    }

    private static bool CanHelp(Resident resident) =>
        resident is { IsChild: false, IsFit: true, SquadId: 0, CaravanId: 0, CampaignId: 0, IsLevy: false };
}
