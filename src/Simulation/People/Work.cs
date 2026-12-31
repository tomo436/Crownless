using Crownless.Simulation.Economy;
using Crownless.Simulation.Time;
using Crownless.Simulation.World;

namespace Crownless.Simulation.People;

/// <summary>Why the smithy is idle right now.</summary>
public enum SmithyProblem
{
    None,
    /// <summary>Only as much coal is left as the winter needs.</summary>
    Coal,
    Iron,
    Wood,
    /// <summary>There is enough of this good in storage.</summary>
    Full,
}

/// <summary>
/// Breaks every job into single steps: walk there, do something, hold something. After each step the next one is
/// decided anew, so work can be interrupted at any time and continued later.
/// </summary>
internal static class Work
{
    private const int WoodPerTree = 4;
    private const int BestGrainPerField = 10;
    private const int MeatPerHunt = 3;
    private const int MeatPerWinterHunt = 2;
    private const int FurPercent = 15;
    private const int SaltPercent = 20;
    private const int MaxGrainCarried = 20;
    private const int StonePerTrip = 3;
    private const int IronPerTrip = 2;
    private const int GoldPerTrip = 4;
    private const int WoolPerSheep = 2;

    private const int TreeRange = 30;
    private const int HuntRange = 14;
    private const int HuntAttempts = 40;
    private const int PastureRange = 4;
    private const int SheepAttempts = 12;

    private const int BuildStepTicks = 50;
    private const int HelperBuildSpeed = 1;
    private const int BuilderBuildSpeed = 2;
    private const float DiligentFactor = 0.8f;
    private const float ToolFactor = 0.75f;

    /// <summary>How much faster everyone works per point of the leader's administration above the average.</summary>
    private const float AdministrationFactor = 0.02f;
    private const int AverageAdministration = 5;

    /// <summary>Work steps until a tool breaks. With full work it lasts about a year.</summary>
    public const int UsesPerTool = 60;

    /// <summary>Warm clothing lasts two winters.</summary>
    public const int ClothesDuration = 2 * GameDate.TicksPerSeason;

    private const int MealsPerSalt = 20;

    // From these supplies on work rests so that people can do something else.
    private const int MinWoodLimit = 150;
    private const int WoodLimitPerPerson = 2;
    private const int WoodReserve = 10;
    private const float CoalLimitInWinters = 1.5f;

    /// <summary>In the desert only the smithy needs coal.</summary>
    private const int MinCoalLimit = 30;
    private const int FoodLimitPerPerson = 25;
    private const int MinStoneLimit = 100;
    private const int StoneLimitPerPerson = 1;
    private const int IronLimit = 50;
    private const int WoolLimit = 40;
    private const int MinClothesLimit = 20;
    private const int WeaponLimit = 30;

    /// <summary>Is there anything to do for this building right now?</summary>
    public static bool HasWork(GameState game, Structure workplace) => workplace.Kind switch
    {
        StructureKind.Workshop => game.Map.Structures.Any(s => !s.IsBuilt),
        StructureKind.Farmhouse => workplace.Fields.Any(f => Farming.NeedsWork(f, game.Date)),
        StructureKind.Woodcutter => game.Stock[Resource.Wood] < Math.Max(MinWoodLimit, WoodLimitPerPerson * game.Residents.Count),
        StructureKind.HunterLodge => game.Stock.Food < FoodLimitPerPerson * Provisions.CountPortions(game) && HasGame(game, workplace),
        StructureKind.CharcoalKiln =>
            IsProcessing(game, workplace)
            || (CanSpareWood(game, workplace) && game.Stock[Resource.Coal] < Math.Max(MinCoalLimit, CoalLimitInWinters * Provisions.CoalForWinter(game))),
        StructureKind.Bakery =>
            IsProcessing(game, workplace) || game.Stock[Resource.Grain] >= Recipe.For(workplace)!.Input.Amount,
        StructureKind.Quarry => game.Stock[Resource.Stone] < Math.Max(MinStoneLimit, StoneLimitPerPerson * game.Residents.Count),
        StructureKind.Mine => FindMinable(game, workplace).Any(),
        // The sheep keep their coat in winter.
        StructureKind.Pasture => game.Date.Season != Season.Winter && game.Stock[Resource.Wool] < WoolLimit,
        StructureKind.Weaver => IsProcessing(game, workplace)
            || (game.Stock[Resource.Wool] >= Recipe.For(workplace)!.Input.Amount && game.Stock[Resource.Clothes] < Math.Max(MinClothesLimit, game.Residents.Count)),
        StructureKind.Smithy => GetSmithyProblem(game, workplace) == SmithyProblem.None,
        StructureKind.Healer => game.Residents.Any(Disasters.DiseaseBehavior.NeedsCare),
        _ => false,
    };

    public static SmithyProblem GetSmithyProblem(GameState game, Structure smithy)
    {
        Recipe recipe = Recipe.For(smithy)!;
        // Coal for the winter is left untouched.
        if (recipe.Coal > 0 && game.Stock[Resource.Coal] < recipe.Coal + Provisions.CoalForWinter(game)) return SmithyProblem.Coal;
        if (IsProcessing(game, smithy)) return SmithyProblem.None;

        Resource product = recipe.Output.Resource;
        if (game.Stock[product] >= (product == Resource.Tools ? game.Residents.Count : WeaponLimit)) return SmithyProblem.Full;
        if (recipe.Input.Resource == Resource.Wood) return CanSpareWood(game, smithy) ? SmithyProblem.None : SmithyProblem.Wood;
        return game.Stock[Resource.Iron] < recipe.Input.Amount ? SmithyProblem.Iron : SmithyProblem.None;
    }

    /// <summary>Anyone at the storage without a tool takes one along.</summary>
    public static void TryTakeTool(GameState game, Resident resident)
    {
        if (resident.IsLeader || resident.Soldier != Combat.SoldierKind.None || resident.ToolUses > 0 || !game.Stock.TryTake(new Goods(Resource.Tools, 1))) return;
        resident.ToolUses = UsesPerTool;
    }

    /// <summary>Before and during the cold season everyone puts on warm clothing when eating, while there is any.</summary>
    public static void TryTakeClothes(GameState game, Resident resident)
    {
        if (game.Date.Season is not (Season.Autumn or Season.Winter) || resident.ClothesTicks > 0) return;
        if (game.Stock.TryTake(new Goods(Resource.Clothes, 1))) resident.ClothesTicks = ClothesDuration;
    }

    /// <summary>One piece of salt seasons many meals.</summary>
    public static bool TrySaltMeal(GameState game)
    {
        if (game.SaltedMeals == 0 && game.Stock.TryTake(new Goods(Resource.Salt, 1))) game.SaltedMeals = MealsPerSalt;
        if (game.SaltedMeals == 0) return false;
        game.SaltedMeals--;
        return true;
    }

    public static bool TryStart(GameState game, Resident resident)
    {
        Structure? employer = resident.EmployerId is { } id ? game.Map.FindStructure(id) : null;
        Recipe? recipe = employer is null ? null : Recipe.For(employer);

        if (resident.Carrying is { } goods)
        {
            if (recipe is not null && goods == recipe.Input) return TryProduce(game, resident, employer!);
            bool canCarryMore = goods.Resource == Resource.Grain && goods.Amount < MaxGrainCarried;
            if (canCarryMore && employer?.Kind == StructureKind.Farmhouse && TryFarm(game, resident, employer, FieldState.Ripe)) return true;
            return TryDeliver(game, resident);
        }

        bool hasJob = employer?.Kind switch
        {
            null => false,
            StructureKind.Workshop => TryBuild(game, resident),
            StructureKind.Farmhouse =>
                TryFarm(game, resident, employer, FieldState.Ripe) || TryFarm(game, resident, employer, FieldState.Fallow),
            StructureKind.Woodcutter => TryChop(game, resident, employer),
            StructureKind.HunterLodge => TryHunt(game, resident, employer),
            StructureKind.Quarry or StructureKind.Mine => HasWork(game, employer) && TryMine(game, resident, employer),
            StructureKind.Pasture => HasWork(game, employer) && TryShear(game, resident, employer),
            StructureKind.Healer => TryHeal(game, resident),
            _ => recipe is not null && HasWork(game, employer) && TryFetch(game, resident, employer),
        };
        // Anyone with nothing to do helps at the construction site. This includes the leader.
        return hasJob || TryBuild(game, resident);
    }

    public static int GetDuration(GameState game, Resident resident)
    {
        int ticks = resident.Task.Kind switch
        {
            TaskKind.ChopTree => 100,
            TaskKind.Hunt => 120,
            TaskKind.BreakStone => 120,
            TaskKind.MineIron or TaskKind.MineGold => 160,
            TaskKind.Sow or TaskKind.Harvest => 40,
            TaskKind.Produce => game.Map.FindStructure(resident.Task.StructureId) is { } workplace ? Recipe.For(workplace)?.Ticks ?? 0 : 0,
            TaskKind.Build => BuildStepTicks,
            TaskKind.Extinguish => 30,
            TaskKind.Heal => 60,
            TaskKind.Shear => 160,
            _ => 5,
        };
        float factor = resident.Traits.Contains(Trait.Diligent) ? DiligentFactor : 1f;
        if (resident.ToolUses > 0 && IsLabor(resident.Task.Kind)) factor *= ToolFactor;
        return (int)(ticks * factor * GetAdministrationFactor(game));
    }

    public static int GetGrainPerField(GameState game, Structure farm) => Disasters.WeatherBehavior.GetGrain(game, farm, BestGrainPerField);

    /// <summary>Good administration speeds up all work, bad administration slows it down.</summary>
    public static float GetAdministrationFactor(GameState game) => 1 - AdministrationFactor * ((game.Leader?.Administration ?? AverageAdministration) - AverageAdministration);

    /// <summary>
    /// Applies the result of a work step. If the world has changed in the meantime, simply nothing happens.
    /// </summary>
    public static void Complete(GameState game, Resident resident)
    {
        (TaskKind kind, int structureId, TilePos target) = resident.Task;
        Structure? structure = game.Map.FindStructure(structureId);
        if (resident.ToolUses > 0 && IsLabor(kind)) resident.ToolUses--;
        switch (kind)
        {
            case TaskKind.ChopTree when game.Map.HasTree(target.X, target.Y):
                game.Map.SetTree(target.X, target.Y, false);
                resident.Carrying = new Goods(Resource.Wood, WoodPerTree);
                break;
            case TaskKind.Hunt when game.Wildlife.TryTake(target):
                resident.Carrying = new Goods(Resource.Meat, game.Date.Season == Season.Winter ? MeatPerWinterHunt : MeatPerHunt);
                // Animals in the cold have thick fur.
                if (game.Map.GetBiome(target) == Biome.Snow && game.Fate.Next(100) < FurPercent) game.Stock.Add(new Goods(Resource.Clothes, 1));
                break;
            case TaskKind.BreakStone when game.Map.GetDeposit(target) == Deposit.Stone:
                resident.Carrying = new Goods(Resource.Stone, StonePerTrip);
                // Between the rocks of the desert lies salt.
                if (game.Map.GetBiome(target) == Biome.Desert && game.Fate.Next(100) < SaltPercent) game.Stock.Add(new Goods(Resource.Salt, 1));
                break;
            case TaskKind.MineIron when game.Map.GetDeposit(target) == Deposit.Iron:
                resident.Carrying = new Goods(Resource.Iron, IronPerTrip);
                break;
            case TaskKind.MineGold when game.Map.GetDeposit(target) == Deposit.Gold:
                resident.Carrying = new Goods(Resource.Gold, GoldPerTrip);
                break;
            case TaskKind.Shear when structure is not null:
                resident.Carrying = new Goods(Resource.Wool, WoolPerSheep);
                break;
            case TaskKind.Sow or TaskKind.Harvest when structure is not null:
                CompleteFieldWork(game, resident, structure, target);
                break;
            case TaskKind.FetchInput when structure is not null && Recipe.For(structure) is { } recipe:
                if (game.Stock.TryTake(recipe.Input)) resident.Carrying = recipe.Input;
                TryTakeTool(game, resident);
                break;
            case TaskKind.Produce when structure is not null && Recipe.For(structure) is { } recipe:
                if (resident.Carrying == recipe.Input && game.Stock.TryTake(new Goods(Resource.Coal, recipe.Coal))) resident.Carrying = recipe.Output;
                break;
            case TaskKind.Deliver when resident.Carrying is { } goods:
                game.Stock.Add(goods);
                resident.Carrying = null;
                TryTakeTool(game, resident);
                break;
            case TaskKind.Extinguish when structure is not null:
                Disasters.FireBehavior.Extinguish(game, structure);
                break;
            case TaskKind.Heal when game.Residents.FirstOrDefault(r => r.Id == structureId) is { } patient && Disasters.DiseaseBehavior.NeedsCare(patient):
                Disasters.DiseaseBehavior.Care(patient);
                break;
            case TaskKind.Build when structure is { IsBuilt: false }:
                bool isBuilder = resident.EmployerId is { } id && game.Map.FindStructure(id)?.Kind == StructureKind.Workshop;
                int work = BuildStepTicks * (isBuilder ? BuilderBuildSpeed : HelperBuildSpeed);
                structure.WorkDone = Math.Min(structure.WorkDone + work, structure.Info.BuildWork);
                break;
        }
    }

    // Without this check a baker holding the last grain would be dismissed immediately.
    private static bool IsProcessing(GameState game, Structure workplace) => game.Residents.Any(r =>
        r.EmployerId == workplace.Id && r.Carrying is { } goods && goods == Recipe.For(workplace)?.Input);

    private static bool CanSpareWood(GameState game, Structure workplace) =>
        game.Stock[Resource.Wood] >= WoodReserve + Recipe.For(workplace)!.Input.Amount;

    /// <summary>Activities in which tools help.</summary>
    private static bool IsLabor(TaskKind kind) => kind is TaskKind.ChopTree or TaskKind.Sow or TaskKind.Harvest
        or TaskKind.Produce or TaskKind.Build or TaskKind.BreakStone or TaskKind.MineIron or TaskKind.MineGold or TaskKind.Shear;

    private static void CompleteFieldWork(GameState game, Resident resident, Structure farm, TilePos target)
    {
        int index = farm.FieldTiles.ToList().IndexOf(target);
        if (index < 0) return;

        if (farm.Fields[index] == FieldState.Ripe)
        {
            farm.Fields[index] = FieldState.Fallow;
            int alreadyCarried = resident.Carrying is { Resource: Resource.Grain } grain ? grain.Amount : 0;
            resident.Carrying = new Goods(Resource.Grain, alreadyCarried + GetGrainPerField(game, farm));
        }
        else if (farm.Fields[index] == FieldState.Fallow && Farming.CanSow(game.Date)) farm.Fields[index] = FieldState.Sown;
    }

    private static bool TryFarm(GameState game, Resident resident, Structure farm, FieldState state)
    {
        if (!Farming.NeedsWork(state, game.Date)) return false;

        TaskKind kind = state == FieldState.Ripe ? TaskKind.Harvest : TaskKind.Sow;
        List<TilePos> tiles = farm.FieldTiles
            .Where((tile, i) => farm.Fields[i] == state && !IsTaken(game, resident, kind, tile))
            .ToList();
        if (tiles.Count == 0) return false;

        TilePos nearest = tiles.MinBy(t => DistanceSquared(t, resident.Tile));
        return Go(game, resident, [nearest], new WorkTask(kind, farm.Id, nearest));
    }

    /// <summary>Trees this woodcutter can reach.</summary>
    public static int CountTrees(GameState game, Structure hut)
    {
        int trees = 0;
        for (int y = hut.Position.Y - TreeRange; y <= hut.Position.Y + TreeRange; y++)
        {
            for (int x = hut.Position.X - TreeRange; x <= hut.Position.X + TreeRange; x++)
            {
                if (game.Map.Contains(x, y) && game.Map.HasTree(x, y) && game.IsOnMainland(new TilePos(x, y))) trees++;
            }
        }
        return trees;
    }

    private static bool TryChop(GameState game, Resident resident, Structure hut)
    {
        TilePos? best = null;
        int bestDistance = int.MaxValue;
        for (int y = hut.Position.Y - TreeRange; y <= hut.Position.Y + TreeRange; y++)
        {
            for (int x = hut.Position.X - TreeRange; x <= hut.Position.X + TreeRange; x++)
            {
                var tile = new TilePos(x, y);
                int distance = DistanceSquared(tile, hut.Position);
                if (distance >= bestDistance || !game.Map.Contains(tile) || !game.Map.HasTree(x, y)) continue;
                if (!game.IsOnMainland(tile) || IsTaken(game, resident, TaskKind.ChopTree, tile)) continue;
                best = tile;
                bestDistance = distance;
            }
        }
        if (best is not { } tree) return false;

        return Go(game, resident, Around(tree), new WorkTask(TaskKind.ChopTree, hut.Id, tree));
    }

    /// <summary>How much game lives within range of a hunter's lodge, from 0 to 1, and how many people the area feeds in the long run.</summary>
    public static (float Share, int Feeds) GetWildlife(GameState game, Structure lodge)
    {
        float animals = 0, capacity = 0;
        foreach (int region in game.Wildlife.RegionsAround(lodge.Position, HuntRange))
        {
            animals += game.Wildlife.CountAnimals(region);
            capacity += game.Wildlife.GetCapacity(region);
        }
        return (capacity == 0 ? 0 : animals / capacity, (int)(capacity / Wildlife.DaysToRecover * MeatPerHunt / Needs.MealsPerDay));
    }

    private static bool HasGame(GameState game, Structure lodge) =>
        game.Wildlife.RegionsAround(lodge.Position, HuntRange).Any(r => game.Wildlife.CountAnimals(r) >= 1);

    /// <summary>Animals no other hunter is after yet.</summary>
    private static bool HasFreeGame(GameState game, Resident hunter, int region) => game.Wildlife.CountAnimals(region)
        - game.Residents.Count(r => r != hunter && r.Task.Kind == TaskKind.Hunt && game.Wildlife.RegionOf(r.Task.Target) == region) >= 1;

    private static bool TryHunt(GameState game, Resident resident, Structure lodge)
    {
        HashSet<int> regions = game.Wildlife.RegionsAround(lodge.Position, HuntRange).Where(r => HasFreeGame(game, resident, r)).ToHashSet();
        if (regions.Count == 0) return false;
        for (int i = 0; i < HuntAttempts; i++)
        {
            var tile = new TilePos(
                lodge.Position.X + game.Random.Next(-HuntRange, HuntRange + 1),
                lodge.Position.Y + game.Random.Next(-HuntRange, HuntRange + 1));
            if (!game.Map.IsWalkable(tile) || !game.IsOnMainland(tile) || !regions.Contains(game.Wildlife.RegionOf(tile))) continue;
            // Game lives in the forest. Open land is hunted only if there is no forest nearby.
            bool isForest = game.Map.GetTerrain(tile.X, tile.Y) == Terrain.ForestFloor;
            bool isLastTry = i >= HuntAttempts * 3 / 4;
            if ((isForest || isLastTry) && Go(game, resident, [tile], new WorkTask(TaskKind.Hunt, lodge.Id, tile))) return true;
        }
        return false;
    }

    /// <summary>The sheep graze around the pasture.</summary>
    private static bool TryShear(GameState game, Resident shepherd, Structure pasture)
    {
        for (int i = 0; i < SheepAttempts; i++)
        {
            var tile = new TilePos(
                pasture.Position.X + game.Random.Next(-PastureRange, PastureRange + Structure.Size),
                pasture.Position.Y + game.Random.Next(-PastureRange, PastureRange + Structure.Size));
            if (game.Map.IsWalkable(tile) && game.IsOnMainland(tile) && Go(game, shepherd, [tile], new WorkTask(TaskKind.Shear, pasture.Id, tile))) return true;
        }
        return false;
    }

    private static bool TryMine(GameState game, Resident resident, Structure workplace)
    {
        // If all deposits are taken, two people work at the same one.
        foreach (TilePos target in FindMinable(game, workplace)
            .OrderBy(t => IsTaken(game, resident, MiningTask(game, t), t)).ThenBy(t => DistanceSquared(t, workplace.Position)))
        {
            if (Go(game, resident, Around(target), new WorkTask(MiningTask(game, target), workplace.Id, target))) return true;
        }
        return false;
    }

    /// <summary>Deposits whose yield is still needed. There is never enough gold.</summary>
    private static IEnumerable<TilePos> FindMinable(GameState game, Structure workplace) => Construction.FindDeposits(game, workplace)
        .Where(t => game.Map.GetDeposit(t) != Deposit.Iron || game.Stock[Resource.Iron] < IronLimit);

    private static TaskKind MiningTask(GameState game, TilePos target) => game.Map.GetDeposit(target) switch
    {
        Deposit.Iron => TaskKind.MineIron,
        Deposit.Gold => TaskKind.MineGold,
        _ => TaskKind.BreakStone,
    };

    /// <summary>Goes to the patient. The task carries the number of the person instead of a building.</summary>
    private static bool TryHeal(GameState game, Resident healer) => Disasters.DiseaseBehavior.FindPatient(game, healer) is { } patient
        && Go(game, healer, Around(patient.Destination), new WorkTask(TaskKind.Heal, patient.Id, patient.Destination));

    private static bool TryBuild(GameState game, Resident resident)
    {
        // Always the oldest construction site first, so that one after another gets finished.
        foreach (Structure site in game.Map.Structures.Where(s => !s.IsBuilt))
        {
            List<TilePos> free = site.SurroundingTiles.Where(t => !IsTaken(game, resident, t)).ToList();
            if (Go(game, resident, free, new WorkTask(TaskKind.Build, site.Id, site.Position))) return true;
        }
        return false;
    }

    private static bool TryFetch(GameState game, Resident resident, Structure workplace) =>
        Go(game, resident, StorageAccess(game), new WorkTask(TaskKind.FetchInput, workplace.Id));

    private static bool TryProduce(GameState game, Resident resident, Structure workplace) =>
        Go(game, resident, workplace.AccessTiles.ToList(), new WorkTask(TaskKind.Produce, workplace.Id));

    private static bool TryDeliver(GameState game, Resident resident) =>
        Go(game, resident, StorageAccess(game), new WorkTask(TaskKind.Deliver));

    private static bool Go(GameState game, Resident resident, IReadOnlyCollection<TilePos> goals, WorkTask task) =>
        ResidentBehavior.TryWalk(game, resident, goals, Activity.GoingToWork, task);

    private static List<TilePos> StorageAccess(GameState game) =>
        game.Map.Structures.Where(s => s.Kind == StructureKind.Storage && s.IsBuilt).SelectMany(s => s.AccessTiles).ToList();

    private static bool IsTaken(GameState game, Resident resident, TaskKind kind, TilePos target) =>
        game.Residents.Any(r => r != resident && r.Task.Kind == kind && r.Task.Target == target);

    private static bool IsTaken(GameState game, Resident resident, TilePos standingPlace) =>
        game.Residents.Any(r => r != resident && r.Task.Kind == TaskKind.Build && r.Destination == standingPlace);

    private static TilePos[] Around(TilePos tile) =>
        [new(tile.X, tile.Y + 1), new(tile.X - 1, tile.Y), new(tile.X + 1, tile.Y), new(tile.X, tile.Y - 1)];

    private static int DistanceSquared(TilePos a, TilePos b) => (a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y);
}
