using Crownless.Simulation.Combat;
using Crownless.Simulation.Economy;
using Crownless.Simulation.People;
using Crownless.Simulation.Realms;
using Crownless.Simulation.Time;
using Crownless.Simulation.Trade;
using Crownless.Simulation.World;

namespace Crownless.Simulation.Neighbors;

/// <summary>New villages: emigrants from crowded villages, resettled ruins and your own daughter villages. All numbers are starting values.</summary>
internal static class SettlerBehavior
{
    /// <summary>Including the abandoned ones.</summary>
    public const int MaxVillages = 10;

    /// <summary>Emigrants leave some room for your own daughter villages.</summary>
    private const int MaxForEmigrants = 8;

    // Emigrants from neighbouring villages
    private const int EmigratePercentPerDay = 2;
    private const int EmigrantCount = 10;

    /// <summary>Share of the most residents a village can have, from which it is crowded.</summary>
    private const double Crowded = 0.7;
    private const float MoodToEmigrate = 60f;
    private const int DaysOfFoodToEmigrate = 12;
    private const int MaxDistance = 170;

    // Your settlers
    private const int MinStayingPeople = 5;
    private const int DaysOfFoodToStart = 20;
    private const int WoodPerSettler = 5;
    private const int CoalPerSettler = 4;
    private const int GoldPerSettler = 2;

    /// <summary>This much time has to be left before winter after the arrival.</summary>
    private const int DaysToPrepare = 5;

    // The new village
    private const float DaughterLoyalty = 80f;
    private const float DaughterRelation = 80f;
    private const float StartingMood = 60f;

    /// <summary>Crowded villages send emigrants, but only one group is on the road at a time.</summary>
    public static void StartDay(GameState game)
    {
        if (game.Date.Year == 1 || game.Date.Season > Season.Summer || game.Settlers.Any(s => !s.AreYours)) return;
        foreach (Neighbor home in game.Neighbors.Where(n => IsCrowded(n)).ToList())
        {
            if (game.Random.Next(100) < EmigratePercentPerDay && TryEmigrate(game, home)) return;
        }
    }

    public static void Update(GameState game)
    {
        foreach (Settlers settlers in game.Settlers.ToArray())
        {
            // Settlers squeeze through anywhere, because they have no home left to return to.
            if (ColumnWalk.Advance(game, settlers) == ColumnWalk.Result.Blocked) settlers.Step = settlers.NextStep;
            if (settlers.Step == settlers.NextStep) TrySettle(game, settlers);
        }
    }

    /// <summary>Whether a village fits here. For a quick look, without searching for a route.</summary>
    public static SettleProblem CheckSite(GameState game, TilePos center) =>
        CountVillages(game) >= MaxVillages ? SettleProblem.TooManyVillages : NeighborPlacer.CheckSite(game, center);

    public static SettleProblem CheckNew(GameState game) => game.Settlers.Any(s => s.AreYours) ? SettleProblem.AlreadyOnTheRoad
        : CountVillages(game) >= MaxVillages ? SettleProblem.TooManyVillages : SettleProblem.None;

    /// <returns>Null if there is no route. The place has to be checked beforehand.</returns>
    public static SettlementPlan? Plan(GameState game, TilePos from, TilePos center, IReadOnlyList<TilePos> plots, int ruinId = 0)
    {
        List<TilePos> around = Enumerable.Range(center.Y - 1, Structure.Size + 2).SelectMany(y => Enumerable.Range(center.X - 1, Structure.Size + 2).Select(x => new TilePos(x, y)))
            .Where(t => t.X < center.X || t.Y < center.Y || t.X >= center.X + Structure.Size || t.Y >= center.Y + Structure.Size).ToList();
        // With its own pathfinder, otherwise merely planning would change the course of the game.
        if (new Pathfinder(game.Map).FindPath(from, around) is not { Count: > 0 } path) return null;
        List<TilePos> route = [from, .. path];
        return new SettlementPlan(center, plots, ruinId, route, (ColumnWalk.CountTicks(game, route) + GameDate.TicksPerDay - 1) / GameDate.TicksPerDay);
    }

    public static SettlementPlan? PlanOwn(GameState game, TilePos center) =>
        CheckSite(game, center) == SettleProblem.None ? Plan(game, FindStart(game), center, NeighborPlacer.FindPlots(game, center)) : null;

    public static SettlementPlan? PlanOwn(GameState game, Neighbor ruin) => IsFreeRuin(game, ruin) ? Plan(game, FindStart(game), ruin.Center, ruin.Plots, ruin.Id) : null;

    /// <summary>Your settlers gather beside the fire.</summary>
    private static TilePos FindStart(GameState game) =>
        game.Map.Structures.First(s => s.Kind == StructureKind.Campfire).AccessTiles.FirstOrDefault(game.Map.IsWalkable, game.Map.Start);

    public static bool IsFreeRuin(GameState game, Neighbor ruin) => ruin.IsAbandoned && ruin.Battle is null && game.Settlers.All(s => s.RuinId != ruin.Id);

    public static SettleProblem Check(GameState game, SettlementPlan plan, int count)
    {
        if (count is < Settlers.MinCount or > Settlers.MaxCount) throw new ArgumentOutOfRangeException(nameof(count));
        if (game.Settlers.Any(s => s.AreYours)) return SettleProblem.AlreadyOnTheRoad;
        SettleProblem site = plan.RuinId == 0 ? CheckSite(game, plan.Center) : IsFreeRuin(game, game.FindNeighbor(plan.RuinId)!) ? SettleProblem.None : SettleProblem.Taken;
        if (site != SettleProblem.None) return site;
        if (game.Date.Season == Season.Winter) return SettleProblem.Winter;
        if (plan.Days + DaysToPrepare > CaravanBehavior.DaysUntilWinter(game.Date)) return SettleProblem.TooLate;
        if (GetVolunteers(game).Take(count).Count() < count || game.Villagers - count < MinStayingPeople) return SettleProblem.TooFewPeople;
        if (game.Stock.Food < CountMeals(plan.Days + DaysOfFoodToStart, count)) return SettleProblem.NotEnoughFood;
        if (game.Stock[Resource.Wood] < WoodPerSettler * count) return SettleProblem.NotEnoughWood;
        return game.Stock[Resource.Coal] < CoalPerSettler * count ? SettleProblem.NotEnoughCoal : SettleProblem.None;
    }

    /// <summary>What they take from your storage. Gold only as far as there is any.</summary>
    public static IReadOnlyList<Goods> GetSupplies(GameState game, SettlementPlan plan, int count)
    {
        int meals = CountMeals(plan.Days + DaysOfFoodToStart, count);
        // Both kinds of food in the same proportion as in the storage.
        int meat = game.Stock.Food == 0 ? 0 : (int)Math.Ceiling((double)meals * game.Stock[Resource.Meat] / game.Stock.Food);
        meat = Math.Min(meat, game.Stock[Resource.Meat]);
        return new Goods[]
        {
            new(Resource.Wood, WoodPerSettler * count), new(Resource.Coal, CoalPerSettler * count), new(Resource.Bread, meals - meat), new(Resource.Meat, meat),
            new(Resource.Gold, Math.Min(GoldPerSettler * count, game.Stock[Resource.Gold])),
        }.Where(g => g.Amount > 0).ToList();
    }

    /// <summary>The people leave your village for good.</summary>
    public static SettleProblem Send(GameState game, SettlementPlan plan, int count)
    {
        SettleProblem problem = Check(game, plan, count);
        if (problem != SettleProblem.None) return problem;
        Settlers settlers = Create(plan, homeId: 0, count);
        foreach (Goods goods in GetSupplies(game, plan, count))
        {
            game.Stock.TryTake(goods);
            settlers.Supplies.Add(goods);
        }
        foreach (Resident resident in GetVolunteers(game).Take(count).ToList())
        {
            game.RemoveResident(resident);
            ResidentBehavior.Release(resident);
            if (resident.Carrying is { } carried) game.Stock.Add(carried);
        }
        game.AddSettlers(settlers);
        return SettleProblem.None;
    }

    /// <summary>All villages, including the ones about to be founded.</summary>
    private static int CountVillages(GameState game) => game.Neighbors.Count + game.Settlers.Count(s => s.RuinId == 0);

    /// <summary>Preferably people without a job. Leader, successor, soldiers and squads stay.</summary>
    private static IEnumerable<Resident> GetVolunteers(GameState game) => game.Residents
        .Where(r => r is { IsLeader: false, IsWounded: false, Soldier: SoldierKind.None, SquadId: 0, CaravanId: 0, CampaignId: 0, IsLevy: false }
            && r != game.Successor && r.Health >= Fighting.WoundedBelow)
        .OrderBy(r => r.EmployerId is not null)
        .ThenByDescending(r => r.Id);

    private static int CountMeals(int days, int people) => (int)Math.Ceiling(days * Needs.MealsPerDay * people);

    private static bool IsCrowded(Neighbor village) => !village.IsAbandoned && village.Battle is null && village.AwayFighters == 0
        && village.Residents >= Crowded * Math.Min(Neighbor.MaxResidents, village.Plots.Count * Neighbor.ResidentsPerHouse)
        && village.Mood >= MoodToEmigrate && NeighborEconomy.DaysOfFood(village) >= DaysOfFoodToEmigrate;

    /// <summary>A ruin nearby comes first, because houses are still standing there.</summary>
    private static bool TryEmigrate(GameState game, Neighbor home)
    {
        TilePos start = home.Square.FirstOrDefault(t => game.Map.IsWalkable(t) && game.IsOnMainland(t), home.Center);
        SettlementPlan? plan = null;
        if (game.Neighbors.Where(n => IsFreeRuin(game, n) && NeighborTrade.Distance(n, home) <= MaxDistance).MinBy(n => (NeighborTrade.Distance(n, home), n.Id)) is { } ruin)
        {
            plan = Plan(game, start, ruin.Center, ruin.Plots, ruin.Id);
        }
        else if (CountVillages(game) < MaxForEmigrants && NeighborPlacer.FindSiteNear(game, home, MaxDistance) is { } center)
        {
            plan = Plan(game, start, center, NeighborPlacer.FindPlots(game, center));
        }
        if (plan is null || plan.Days + DaysToPrepare > CaravanBehavior.DaysUntilWinter(game.Date)) return false;

        Settlers settlers = Create(plan, home.Id, EmigrantCount);
        // They get their share of everything.
        foreach (Goods goods in home.Stock.Contents.Select(g => g with { Amount = g.Amount * EmigrantCount / home.Residents }).Where(g => g.Amount > 0).ToList())
        {
            home.Stock.TryTake(goods);
            settlers.Supplies.Add(goods);
        }
        home.Residents -= EmigrantCount;
        game.AddSettlers(settlers);
        game.AddNews(new SettlersLeft(home.Name, EmigrantCount, plan.RuinId == 0 ? null : game.FindNeighbor(plan.RuinId)!.Name));
        return true;
    }

    private static Settlers Create(SettlementPlan plan, int homeId, int count) =>
        new() { HomeId = homeId, Count = count, Center = plan.Center, Plots = plan.Plots, RuinId = plan.RuinId, Route = plan.Route };

    /// <summary>Waits as long as someone is standing where the houses will be.</summary>
    private static void TrySettle(GameState game, Settlers settlers)
    {
        Neighbor? village = game.FindNeighbor(settlers.RuinId);
        int houses = (settlers.Count + Neighbor.ResidentsPerHouse - 1) / Neighbor.ResidentsPerHouse;
        List<TilePos> sites = settlers.Plots.Take(houses).Skip(village?.HouseCount ?? 0).ToList();
        if (village is null) sites.Add(settlers.Center);
        HashSet<TilePos> tiles = sites.SelectMany(WorldMap.GetArea).ToHashSet();
        if (game.People.Concat<Creature>(game.Enemies).Any(c => tiles.Contains(c.Tile) || c.Path.Any(tiles.Contains))) return;

        game.RemoveSettlers(settlers);
        if (village is null) village = NeighborPlacer.Found(game, settlers.Center, settlers.Plots, houses);
        else if (village.HouseCount < houses)
        {
            village.HouseCount = houses;
            game.Map.SetOccupied(tiles, true);
        }
        village.Residents = village.ResidentsAtNewYear = settlers.Count;
        village.Mood = StartingMood;
        village.Harvest = NeighborEconomy.PickHarvest(game.Random);
        village.HungryDays = village.WoundedFighters = 0;
        village.Relation = settlers.AreYours ? DaughterRelation : Neighbor.StartingRelation;
        village.LastVisit = null;
        village.LastRaidTick = null;
        village.NextTalkTick = 0;
        village.Fealty = null;
        village.Vassalage = null;
        foreach (Goods goods in settlers.Supplies.Contents) village.Stock.Add(goods);
        Join(game, village, settlers);
    }

    /// <summary>A daughter village has the same lord as the village it comes from.</summary>
    private static void Join(GameState game, Neighbor village, Settlers settlers)
    {
        if (settlers.AreYours)
        {
            RealmBehavior.Adopt(game, village, DaughterLoyalty);
            game.AddNews(new DaughterFounded(village.Name, settlers.RuinId != 0));
            return;
        }
        Neighbor home = game.FindNeighbor(settlers.HomeId)!;
        string? lord = null;
        if (home.Vassalage is not null)
        {
            RealmBehavior.Adopt(game, village, RealmBehavior.LoyaltyAfterConsent);
            lord = game.Realm!.Name;
        }
        else if (game.KingdomOf(home) is { } kingdom && game.VassalsOf(kingdom).Count() < Kingdom.MaxVassals)
        {
            KingdomBehavior.Bind(kingdom, village);
            village.Fealty!.Bond.Loyalty = RealmBehavior.LoyaltyAfterConsent;
            lord = game.FindNeighbor(kingdom.CapitalId)!.Name;
        }
        game.AddNews(new VillageFounded(village.Name, home.Name, settlers.RuinId != 0, lord));
    }
}
