using Crownless.Simulation.Combat;
using Crownless.Simulation.Economy;
using Crownless.Simulation.People;
using Crownless.Simulation.Recruiting;
using Crownless.Simulation.Trade;
using Crownless.Simulation.World;

namespace Crownless.Simulation.Tests;

/// <summary>Plays like a sensible person: builds one thing after another as soon as there is enough wood.</summary>
internal sealed class Player(GameState game, params StructureKind[] plan)
{
    public static readonly StructureKind[] GoodPlan =
        [StructureKind.Farmhouse, StructureKind.Woodcutter, StructureKind.CharcoalKiln, StructureKind.Bakery, StructureKind.HunterLodge];

    /// <summary>For a village that grows by persuasion.</summary>
    public static readonly StructureKind[] GrowingPlan =
    [
        .. GoodPlan, StructureKind.Hut, StructureKind.Farmhouse, StructureKind.HunterLodge, StructureKind.Hut,
        StructureKind.Woodcutter, StructureKind.Farmhouse, StructureKind.Hut, StructureKind.Bakery,
    ];

    private const int BearDistance = 14;
    private const int TicksBetweenPlans = 100;
    private const int EnoughDays = 15;
    private const int MaxSoldiers = 4;
    private const int ResidentsForSoldiers = 14;
    private const int ResidentsForCaravans = 10;
    private static readonly StructureKind[] DefensePlan = [StructureKind.Quarry, StructureKind.Smithy, StructureKind.Barracks];
    private const int ResidentsPerKiln = 18;
    private const int ResidentsPerWoodcutter = 12;
    private const int LowWood = 40;
    private const int ForestStep = 8;
    private const int ForestRadius = 12;
    private const int EnoughTrees = 60;
    private const int EnoughGame = 6;
    private const int LodgesPerRegion = 2;
    private const int ResidentsPerFarm = 5;
    /// <summary>Meals per resident that are not sold. The bread has to last until the next harvest.</summary>
    private const int FoodReserve = 18;

    private const int MaxSites = 2;
    private const int ResidentsForWorkshop = 12;
    private const int ResidentsForHealer = 20;
    private const int ResidentsForWool = 16;
    private const int ResidentsForChapel = 25;
    private const int ResidentsPerTower = 18;
    private const int GrainPerBakery = 200;
    private const int FarmsPerBakery = 3;

    private readonly Queue<StructureKind> _plan = new(plan);

    /// <summary>Whether the player talks to strangers.</summary>
    public bool Recruits { get; init; }

    /// <summary>Talks to strangers only while the food lasts this many days.</summary>
    public float MinDaysOfFood { get; init; }

    /// <summary>Pays the bandits what they demand.</summary>
    public bool Pays { get; init; }

    /// <summary>Builds quarry, smithy and barracks and trains archers, all at the real costs.</summary>
    public bool Defends { get; init; }

    /// <summary>Sells merchants what exceeds the own need, and buys salt and clothing.</summary>
    public bool Trades { get; init; }

    /// <summary>Builds a trading post and sends surplus goods where they earn the most.</summary>
    public bool SendsCaravans { get; init; }

    /// <summary>Digs wells next to the fields and builds a house for a healer before disasters come.</summary>
    public bool Prepares { get; init; } = true;

    /// <summary>Quarries stone for townhouses, a chapel and watchtowers, and makes clothing from the wool of its own sheep.</summary>
    public bool Urbanizes { get; init; }

    /// <summary>Buys nothing while serving a lord.</summary>
    public bool Saves { get; init; }

    /// <summary>Sends the strongest free squad with every caravan.</summary>
    public bool Escorts { get; init; }

    /// <summary>All news while the player sends caravans.</summary>
    public List<News> News { get; } = [];

    /// <summary>Gold earned by caravans so far, and their number.</summary>
    public (int Gold, int Trips) Caravans => (News.OfType<CaravanTraded>().Sum(t => t.Result.Earned), News.OfType<CaravanTraded>().Count());

    /// <summary>Gold earned by trading so far.</summary>
    public int Earned { get; private set; }

    /// <summary>Continues building according to plan when housing, food or coal run short.</summary>
    public bool Expands { get; init; }

    public void Play(int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            if (_plan.TryPeek(out StructureKind next) && CanAfford(next))
            {
                Build(game, next, next switch
                {
                    StructureKind.Woodcutter => FindForest(),
                    StructureKind.Well => game.Map.Structures.FirstOrDefault(s => NeedsWell(s))?.Position ?? game.Map.Start,
                    StructureKind.HunterLodge => FindHuntingGround() ?? game.Map.Start,
                    _ => game.Map.Start,
                });
                _plan.Dequeue();
            }
            if (Expands && _plan.Count == 0 && game.Date.Tick % TicksBetweenPlans == 0 && FindNeed() is { } need) _plan.Enqueue(need);
            if (Expands && game.Date.Tick % TicksBetweenPlans == 0) SecureFuel();
            if (game.Successor is null && game.Residents.FirstOrDefault(r => r is { IsLeader: false, IsChild: false, IsLevy: false }) is { } heir) game.NameSuccessor(heir);
            if (Expands && game.Date.Tick % TicksBetweenPlans == 0 && game.Residents.FirstOrDefault(r => game.CheckMarriage(r) == MarriageProblem.None && r.IsFemale != game.Leader!.IsFemale) is { } partner) game.TryMarry(partner);
            if (Recruits) Recruit();
            if (Defends) TrainSoldiers();
            if (Pays) game.TryPayBandits();
            if (SendsCaravans && game.Date.Tick % TicksBetweenPlans == 0) SendCaravan();
            if (Trades && game.Date.Tick % TicksBetweenPlans == 0 && game.Merchant is { IsTrading: true } merchant) Trade(merchant);
            game.Advance();
        }
    }

    private static bool IsFood(Resource resource) => resource is Resource.Bread or Resource.Meat;

    /// <summary>Without enough wood and coal for the winter, woodcutters and charcoal burners come first, otherwise the hunters take all their people.</summary>
    private void SecureFuel()
    {
        Prefer(StructureKind.Woodcutter, game.Stock[Resource.Wood] < LowWood);
        Prefer(StructureKind.CharcoalKiln, game.Stock[Resource.Coal] < Provisions.CoalForWinter(game.Residents.Count));
    }

    private void Prefer(StructureKind kind, bool isUrgent)
    {
        WorkPriority priority = isUrgent ? WorkPriority.High : WorkPriority.Normal;
        foreach (Structure workplace in game.Map.Structures.Where(s => s.Kind == kind && s.Priority != priority)) game.SetPriority(workplace, priority);
    }

    private (Resource Resource, int Reserve)[] Surplus =>
    [
        (Resource.Wood, 60), (Resource.Coal, Provisions.CoalForWinter(game.Residents.Count) + 20),
        (Resource.Clothes, game.Residents.Count), (Resource.Stone, 30), (Resource.Bread, FoodReserve * game.Residents.Count), (Resource.Meat, FoodReserve * game.Residents.Count),
    ];

    /// <summary>What is not available at home and is bought on the way with the earned gold.</summary>
    private static readonly Goods[] Souvenirs = [new(Resource.Salt, 5), new(Resource.Clothes, 2)];

    private void SendCaravan()
    {
        News.AddRange(game.TakeNews());
        if (game.Residents.Count < ResidentsForCaravans) return;
        if (game.Map.Structures.FirstOrDefault(s => s.Kind == StructureKind.TradingPost) is not { } post)
        {
            if (!_plan.Contains(StructureKind.TradingPost)) _plan.Enqueue(StructureKind.TradingPost);
            return;
        }

        const int Carriers = 2;
        int room = Carriers * Caravan.LoadPerCarrier;
        var load = new List<Goods>();
        foreach ((Resource resource, int reserve) in Surplus)
        {
            if (IsFood(resource) && Provisions.DaysOfFood(game) < EnoughDays + 3) continue;
            int amount = Math.Min(room, game.Stock[resource] - reserve);
            if (amount < Prices.GetLot(resource)) continue;
            load.Add(new Goods(resource, amount));
            room -= amount;
        }
        if (room > Caravan.LoadPerCarrier) return;
        int escort = !Escorts ? 0 : game.Squads.Where(s => s is { IsProfessional: true, IsRouted: false, IsEscorting: false })
            .MaxBy(s => game.GetMembers(s).Count())?.Id ?? 0;
        // Get to know every nearby village once, then go where it pays most per day of travel.
        var plans = game.Neighbors.Where(n => !n.IsAbandoned).Select(n => new CaravanPlan(n.Id, Carriers, load, Souvenirs, EscortId: escort))
            .Where(p => game.CheckCaravan(post, p) == CaravanProblem.None)
            .OrderByDescending(p => (game.EstimateCaravan(p)?.Earned ?? 60.0) / game.GetTravelDays(game.FindNeighbor(p.NeighborId)!));
        if (plans.FirstOrDefault() is { } best) game.SendCaravan(post, best);
    }

    private void Trade(Merchant merchant)
    {
        int before = game.Stock[Resource.Gold];
        foreach ((Resource resource, int reserve) in Surplus)
        {
            while (game.Stock[resource] > reserve + Prices.GetLot(resource) && (!IsFood(resource) || Provisions.DaysOfFood(game) > EnoughDays + 3) && game.TrySell(resource)) { }
        }
        Earned += game.Stock[Resource.Gold] - before;
        int reserveOfGold = 10 * game.Residents.Count(r => r.Soldier != SoldierKind.None);
        // Anyone wanting to buy their freedom saves up for the price.
        if (Saves && game.Lord is not null) return;
        foreach (Resource luxury in new[] { Resource.Clothes, Resource.Salt })
        {
            while (game.Stock[luxury] < Prices.GetLot(luxury) && game.GetPurchase(merchant, luxury).Price <= game.Stock[Resource.Gold] - reserveOfGold && game.TryBuy(luxury)) { }
        }
    }

    private bool IsNearBear(Stranger stranger) => game.Animals.Any(a => Fighting.Distance(a.Tile, stranger.Person.Tile) <= BearDistance);

    private bool CanAfford(StructureKind kind) =>
        game.Stock[Resource.Wood] >= StructureInfo.Get(kind).WoodCost && game.Stock[Resource.Stone] >= StructureInfo.Get(kind).StoneCost;

    private StructureKind? FindNeed()
    {
        int residents = game.Residents.Count;
        // Finish building first, otherwise all the wood is tied up in construction sites.
        if (game.Map.Structures.Count(s => !s.IsBuilt) >= MaxSites) return null;
        if (residents >= ResidentsForWorkshop && Count(StructureKind.Workshop) == 0) return StructureKind.Workshop;
        bool hasIdleHands = game.Residents.Count(r => r is { IsLeader: false, EmployerId: null, SquadId: 0, Soldier: SoldierKind.None }) > 1;
        bool needsFood = hasIdleHands && Provisions.DaysOfFood(game) < EnoughDays;
        // Farms yield nothing until autumn, so do not wait for hunger.
        if (Count(StructureKind.Farmhouse) * ResidentsPerFarm * Fertility < 100 * (residents + ResidentsPerFarm)) return StructureKind.Farmhouse;
        if (Count(StructureKind.Bakery) * FarmsPerBakery * 100 < Count(StructureKind.Farmhouse) * Fertility || (needsFood && Count(StructureKind.Bakery) * GrainPerBakery < game.Stock[Resource.Grain])) return StructureKind.Bakery;
        if (needsFood && !game.Map.Structures.Any(s => s.Kind == StructureKind.HunterLodge && game.Residents.All(r => r.EmployerId != s.Id)) && FindHuntingGround() is not null) return StructureKind.HunterLodge;
        if (Count(StructureKind.Woodcutter) * ResidentsPerWoodcutter < residents) return StructureKind.Woodcutter;
        if (Count(StructureKind.CharcoalKiln) * ResidentsPerKiln < residents) return StructureKind.CharcoalKiln;
        if (Urbanizes && FindTownNeed(residents) is { } need) return need;
        if (game.Housing <= residents) return Urbanizes && CanAfford(StructureKind.Townhouse) ? StructureKind.Townhouse : StructureKind.Hut;
        if (!Prepares || game.Date.Year < 2) return NeedForDefense(residents);
        if (game.Map.Structures.Any(s => NeedsWell(s))) return StructureKind.Well;
        return residents >= ResidentsForHealer && Count(StructureKind.Healer) == 0 ? StructureKind.Healer : NeedForDefense(residents);
    }

    private StructureKind? FindTownNeed(int residents)
    {
        if (residents >= ResidentsForSoldiers && Count(StructureKind.Quarry) == 0) return StructureKind.Quarry;
        if (residents >= ResidentsForWool && Count(StructureKind.Pasture) == 0) return StructureKind.Pasture;
        if (residents >= ResidentsForWool && Count(StructureKind.Weaver) == 0) return StructureKind.Weaver;
        if (residents >= ResidentsPerTower * (Count(StructureKind.Watchtower) + 1)) return StructureKind.Watchtower;
        return residents >= ResidentsForChapel && Count(StructureKind.Chapel) * GameState.SeatsPerChapel < residents ? StructureKind.Chapel : null;
    }

    /// <summary>Poor soil needs more fields for the same number of people.</summary>
    private int Fertility => Disasters.WeatherBehavior.GetFertility(game.Climate, hasWell: Prepares);

    /// <summary>Fields between forest and cliffs may have no room for a well.</summary>
    private bool NeedsWell(Structure farm) => farm.Kind == StructureKind.Farmhouse && !game.IsWatered(farm)
        && !game.Map.Structures.Any(s => s.Kind == StructureKind.Well && farm.DistanceTo(s.Position) <= Disasters.WeatherBehavior.WellRange + 6);

    private StructureKind? NeedForDefense(int residents)
    {
        return Defends && residents >= ResidentsForSoldiers ? DefensePlan.Where(k => Count(k) == 0).Cast<StructureKind?>().FirstOrDefault() : null;
    }

    private void TrainSoldiers()
    {
        // Once barracks and bows are there, the workers are needed elsewhere.
        foreach (Structure workplace in game.Map.Structures.Where(s => s.IsBuilt && s.Kind is StructureKind.Quarry or StructureKind.Smithy))
        {
            bool isNeeded = workplace.Kind == StructureKind.Quarry
                ? Count(StructureKind.Barracks) == 0
                : game.Stock[Resource.Bows] == 0 && game.Residents.Count(r => r.Soldier != SoldierKind.None) < MaxSoldiers;
            // Every change reassigns all jobs, so only do it when necessary.
            WorkPriority priority = isNeeded ? WorkPriority.Normal : WorkPriority.Off;
            if (workplace.Priority != priority) game.SetPriority(workplace, priority);
        }
        if (game.Map.Structures.FirstOrDefault(s => s.Kind == StructureKind.Smithy) is { Product: not Resource.Bows } smithy) game.SetProduct(smithy, Resource.Bows);
        if (game.Residents.Count < ResidentsForSoldiers || game.Stock[Resource.Bows] == 0) return;
        if (game.Map.Structures.FirstOrDefault(s => s.Kind == StructureKind.Barracks) is { } barracks) game.Recruit(barracks, SoldierKind.Archer);
    }

    private int Count(StructureKind kind) => game.Map.Structures.Count(s => s.Kind == kind);

    private void Recruit()
    {
        if (game.TalkPartner is null)
        {
            // While there are wolves the leader stays in the village.
            if (game.Animals.Any(a => a.Kind == Combat.AnimalKind.Wolf)) return;
            if (Provisions.DaysOfFood(game) < MinDaysOfFood) return;
            if (game.Strangers.FirstOrDefault(s => s is { IsOpenToTalk: true, IsLeaving: false } && !IsNearBear(s)) is { } next) game.TalkTo(next);
            return;
        }
        if (!game.IsTalking) return;

        game.AskForWish();
        if (game.Stock.Food > game.Residents.Count) game.TryShareMeal();
        while (game.IsTalking) game.MakeOffer(Offer.Wish);
    }

    /// <summary>When the forest near the village runs short, the next woodcutter goes where enough trees are left.</summary>
    private TilePos FindForest()
    {
        TilePos start = game.Map.Start;
        IEnumerable<TilePos> places =
            from dy in Enumerable.Range(-5, 11)
            from dx in Enumerable.Range(-5, 11)
            orderby dx * dx + dy * dy
            select new TilePos(start.X + dx * ForestStep, start.Y + dy * ForestStep);
        return places.Where(p => CountTrees(p) >= EnoughTrees && game.IsOnMainland(p)).FirstOrDefault(start);
    }

    /// <summary>The nearest place where enough game is left and few people hunt yet.</summary>
    private TilePos? FindHuntingGround()
    {
        TilePos start = game.Map.Start;
        IEnumerable<TilePos> places =
            from dy in Enumerable.Range(-1, 3)
            from dx in Enumerable.Range(-1, 3)
            orderby dx * dx + dy * dy
            select new TilePos(start.X + dx * Wildlife.RegionSize, start.Y + dy * Wildlife.RegionSize);
        return places.Where(p => game.Map.Contains(p) && game.IsOnMainland(p) && game.Wildlife.CountAnimals(game.Wildlife.RegionOf(p)) >= EnoughGame
            && game.Map.Structures.Count(s => s.Kind == StructureKind.HunterLodge && game.Wildlife.RegionOf(s.Position) == game.Wildlife.RegionOf(p)) < LodgesPerRegion)
            .Cast<TilePos?>().FirstOrDefault();
    }

    private int CountTrees(TilePos center) => AreaAround(center).Count(t => game.Map.Contains(t) && game.Map.HasTree(t.X, t.Y));

    private static IEnumerable<TilePos> AreaAround(TilePos center) =>
        from y in Enumerable.Range(center.Y - ForestRadius, 2 * ForestRadius + 1)
        from x in Enumerable.Range(center.X - ForestRadius, 2 * ForestRadius + 1)
        select new TilePos(x, y);

    /// <summary>Builds on the nearest free spot next to the starting area and leaves alleys between the houses.</summary>
    public static Structure Build(GameState game, StructureKind kind) => Build(game, kind, game.Map.Start);

    private static Structure Build(GameState game, StructureKind kind, TilePos center)
    {
        for (int distance = 3; distance < 40; distance++)
        {
            for (int dy = -distance; dy <= distance; dy++)
            {
                for (int dx = -distance; dx <= distance; dx++)
                {
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != distance) continue;
                    var position = new TilePos(center.X + dx, center.Y + dy);
                    if (!HasAlleys(game, position)) continue;
                    if (game.TryBuild(kind, position) == PlacementResult.Ok) return game.Map.Structures[^1];
                }
            }
        }
        throw new InvalidOperationException($"No room for {kind}.");
    }

    private static bool HasAlleys(GameState game, TilePos position)
    {
        for (int y = 0; y < Structure.Size; y++)
        {
            for (int x = 0; x < Structure.Size; x++)
            {
                if (game.Map.Structures.Any(s => s.DistanceTo(new TilePos(position.X + x, position.Y + y)) <= 1)) return false;
            }
        }
        return true;
    }

    public static Structure BuildFinished(GameState game, StructureKind kind)
    {
        game.Stock[Resource.Wood] += StructureInfo.Get(kind).WoodCost;
        game.Stock[Resource.Stone] += StructureInfo.Get(kind).StoneCost;
        Structure structure = Build(game, kind);
        structure.WorkDone = structure.Info.BuildWork;
        return structure;
    }
}
