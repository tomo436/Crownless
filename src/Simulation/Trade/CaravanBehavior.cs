using Crownless.Simulation.Combat;
using Crownless.Simulation.Economy;
using Crownless.Simulation.Neighbors;
using Crownless.Simulation.People;
using Crownless.Simulation.Time;
using Crownless.Simulation.World;

namespace Crownless.Simulation.Trade;

/// <summary>Equips caravans and leads them to a neighbouring village and back.</summary>
internal static class CaravanBehavior
{
    private const int RestTicks = GameDate.TicksPerDay / 2;
    public const int LoadingTicks = 50;
    private const float HungryBelow = 40f;

    /// <summary>This close to the village fire or trading post counts as arrived.</summary>
    private const int ArrivalRange = 4;

    /// <summary>Anyone this close to the route returns to it instead of searching for a new one.</summary>
    private const int NearRoute = 10;

    /// <summary>The squad waits for departure this close to the trading post.</summary>
    private const int EscortGathersWithin = 8;

    /// <summary>Spacing of the escorts behind the donkeys, so that they do not all walk on one tile.</summary>
    private const int TicksBetweenEscorts = 8;

    public static CaravanProblem Check(GameState game, Structure post, CaravanPlan plan)
    {
        IEnumerable<Goods> all = plan.Load.Concat(plan.Purchases);
        if (plan.Carriers is < 1 or > Caravan.MaxCarriers || plan.Gold < 0 || all.Any(g => g.Amount < 0 || !Merchant.Wares.Contains(g.Resource))
            || HasDuplicates(plan.Load) || HasDuplicates(plan.Purchases)) throw new ArgumentException("Nobody can carry out this order.", nameof(plan));

        if (post.Kind != StructureKind.TradingPost || !post.IsBuilt) return CaravanProblem.NotBuilt;
        if (game.FindCaravan(post.Id) is not null) return CaravanProblem.Busy;
        if (game.FindNeighbor(plan.NeighborId) is not { IsAbandoned: false } neighbor) return CaravanProblem.Abandoned;
        if (neighbor.IsHostile && !plan.IsGift) return CaravanProblem.Hostile;
        if (game.Date.Season == Season.Winter) return CaravanProblem.Winter;
        int days = 2 * NeighborBehavior.GetTravelDays(game, neighbor) + 1;
        if (days > DaysUntilWinter(game.Date)) return CaravanProblem.TooLate;
        if (FindCandidates(game, post).Take(plan.Carriers).Count() < plan.Carriers) return CaravanProblem.NoOne;
        if (plan.EscortId != 0 && (game.FindSquad(plan.EscortId) is not { IsRouted: false, IsAway: false } squad || game.IsLordGuard(squad) || !SquadBehavior.MembersOf(game, squad).Any())) return CaravanProblem.NoEscort;

        int capacity = plan.Carriers * Caravan.LoadPerCarrier;
        if (plan.Load.Sum(g => g.Amount) > capacity || plan.Purchases.Sum(g => g.Amount) > capacity) return CaravanProblem.TooHeavy;
        if (game.Stock[Resource.Gold] < plan.Gold || plan.Load.Any(g => game.Stock[g.Resource] < g.Amount)) return CaravanProblem.NotEnoughGoods;
        int food = game.Stock.Food - plan.Load.Where(g => g.Resource is Resource.Bread or Resource.Meat).Sum(g => g.Amount);
        return food < CountProvisions(game, neighbor, CountPeople(game, plan)) ? CaravanProblem.NotEnoughFood : CaravanProblem.None;
    }

    /// <summary>Meals for the way there and back. Leftovers return to storage.</summary>
    public static int CountProvisions(GameState game, Neighbor neighbor, int people) =>
        (int)Math.Ceiling((2 * NeighborBehavior.GetTravelDays(game, neighbor) + 1) * Needs.MealsPerDay * people);

    /// <summary>Carriers and escorts.</summary>
    public static int CountPeople(GameState game, CaravanPlan plan) =>
        plan.Carriers + (game.FindSquad(plan.EscortId) is { } squad ? SquadBehavior.MembersOf(game, squad).Count() : 0);

    public static CaravanProblem Send(GameState game, Structure post, CaravanPlan plan)
    {
        CaravanProblem problem = Check(game, post, plan);
        if (problem != CaravanProblem.None) return problem;
        Neighbor neighbor = game.FindNeighbor(plan.NeighborId)!;
        if (FindRoute(game, post, neighbor) is not { } route) return CaravanProblem.Unreachable;

        var caravan = new Caravan { Id = post.Id, Plan = plan, Route = route };
        foreach (Goods goods in plan.Load.Append(new Goods(Resource.Gold, plan.Gold)))
        {
            game.Stock[goods.Resource] -= goods.Amount;
            caravan.Cargo.Add(goods);
        }
        for (int i = CountProvisions(game, neighbor, CountPeople(game, plan)); i > 0; i--)
        {
            Resource meal = game.Stock[Resource.Meat] > game.Stock[Resource.Bread] ? Resource.Meat : Resource.Bread;
            game.Stock[meal]--;
            caravan.Provisions[meal]++;
        }
        foreach (Resident carrier in FindCandidates(game, post).Take(plan.Carriers).ToList())
        {
            ResidentBehavior.Release(carrier);
            carrier.EmployerId = null;
            carrier.CaravanId = caravan.Id;
        }
        if (game.FindSquad(plan.EscortId) is { } squad)
        {
            foreach (Resident escort in SquadBehavior.MembersOf(game, squad))
            {
                escort.CaravanId = caravan.Id;
                escort.IsEscort = true;
            }
            SquadBehavior.StartEscort(game, squad, caravan.Id, route[0]);
        }
        game.AddCaravan(caravan);
        return CaravanProblem.None;
    }

    /// <summary>Cancels the journey if nobody has left yet.</summary>
    public static bool TryCancel(GameState game, Caravan caravan)
    {
        if (caravan.State != CaravanState.Gathering) return false;
        Disband(game, caravan);
        return true;
    }

    public static void Update(GameState game)
    {
        foreach (Caravan caravan in game.Caravans.ToArray())
        {
            List<Resident> members = MembersOf(game, caravan).ToList();
            if (members.Count > 0 && (caravan.State is CaravanState.Outbound or CaravanState.Returning))
            {
                if (AmbushBehavior.Update(game, caravan, members)) EndAmbush(game, caravan, members);
                if (caravan.IsUnderAttack) continue;
            }
            switch (caravan.State)
            {
                case CaravanState.Gathering:
                    foreach (Resident wounded in members.Where(m => m.IsWounded)) Leave(wounded);
                    members.RemoveAll(m => m.CaravanId == 0);
                    if (members.TrueForAll(m => m.IsEscort) || game.Map.FindStructure(caravan.Id) is null) Disband(game, caravan);
                    else if (members.All(m => IsReady(caravan, m))) SetOff(game, caravan, members, CaravanState.Outbound);
                    break;
                case var _ when members.Count == 0:
                    game.RemoveCaravan(caravan);
                    game.AddNews(new CaravanLost(game.FindNeighbor(caravan.Plan.NeighborId)!.Name));
                    break;
                case CaravanState.Outbound when members.All(m => IsThere(game, caravan, m)):
                    Trade(game, caravan, members);
                    break;
                case CaravanState.Resting when --caravan.WaitTicks <= 0:
                    SetOff(game, caravan, members, CaravanState.Returning);
                    break;
                case CaravanState.Returning when members.All(m => IsThere(game, caravan, m)):
                    game.AddNews(new CaravanReturned(game.FindNeighbor(caravan.Plan.NeighborId)!.Name, caravan.Cargo.Contents));
                    Disband(game, caravan);
                    break;
            }
        }
    }

    /// <summary>On the road only the caravan counts, no work and no alarm.</summary>
    /// <returns>True if the resident is travelling and cannot do anything else.</returns>
    public static bool Advance(GameState game, Resident resident)
    {
        if (resident.CaravanId == 0 || game.FindCaravan(resident.CaravanId) is not { State: not CaravanState.Gathering } caravan) return false;
        bool fights = caravan.IsUnderAttack && SquadBehavior.TryFightAsEscort(game, resident);
        if (!fights) resident.Activity = caravan.State == CaravanState.Resting ? Activity.Bartering : Activity.Travelling;
        if (resident.Satiety < HungryBelow && (caravan.Provisions.TryTakeMeal() || caravan.Cargo.TryTakeMeal()))
        {
            resident.Satiety = Needs.Clamp(resident.Satiety + Needs.MealValue);
        }
        if (fights) return true;
        if (resident.NextTile is not null)
        {
            // During an ambush everyone stops.
            if (caravan.IsUnderAttack) Movement.KeepOnlyCurrentStep(resident);
            if (Movement.Advance(resident) && resident.NextTile is not null) Movement.BeginStep(game.Map, resident);
        }
        else if (resident.WaitTicks > 0) resident.WaitTicks--;
        else if (!caravan.IsUnderAttack && caravan.State != CaravanState.Resting && !IsThere(game, caravan, resident)) GoOn(game, caravan, resident);
        return true;
    }

    /// <summary>Lines up at the start of the route, one behind the other.</summary>
    public static bool TryGather(GameState game, Resident resident)
    {
        if (game.FindCaravan(resident.CaravanId) is not { } caravan || game.Map.FindStructure(caravan.Id) is not { } post) return false;
        TilePos place = caravan.Route[Math.Min(GetSlot(game, caravan, resident), caravan.Route.Count - 1)];
        return ResidentBehavior.TryWalk(game, resident, [place], Activity.GoingToCaravan)
            || ResidentBehavior.TryWalk(game, resident, post.AccessTiles.ToList(), Activity.GoingToCaravan);
    }

    public static IEnumerable<Resident> MembersOf(GameState game, Caravan caravan) => game.Residents.Where(r => r.CaravanId == caravan.Id);

    private static bool IsReady(Caravan caravan, Resident member) => member.IsEscort
        ? Fighting.Distance(member.Tile, caravan.Route[0]) <= EscortGathersWithin
        : member.Activity == Activity.Loading;

    private static void SetOff(GameState game, Caravan caravan, List<Resident> members, CaravanState state)
    {
        caravan.State = state;
        foreach (Resident member in members) member.IsTravelling = true;
        Regroup(members);
        if (state != CaravanState.Resting) AmbushBehavior.Plan(game, caravan, members.Count(m => m.SquadId != 0));
    }

    /// <summary>Everyone departs, the escorts one after another.</summary>
    private static void Regroup(List<Resident> members)
    {
        int escorts = 0;
        foreach (Resident member in members)
        {
            // Anyone in mid-step finishes it, otherwise they would jump back.
            ResidentBehavior.Release(member);
            if (member.IsEscort) member.WaitTicks = ++escorts * TicksBetweenEscorts;
        }
    }

    private static void EndAmbush(GameState game, Caravan caravan, List<Resident> members)
    {
        IReadOnlyList<Goods> lost = caravan.Stolen.Contents;
        foreach (Goods goods in lost) caravan.Stolen[goods.Resource] = 0;
        caravan.AmbushSize = 0;
        bool turnsBack = caravan.State == CaravanState.Outbound && caravan.Cargo.Contents.Count == 0;
        game.AddNews(new AmbushEnded(game.FindNeighbor(caravan.Plan.NeighborId)!.Name, lost, turnsBack));
        if (turnsBack) SetOff(game, caravan, members, CaravanState.Returning);
        else Regroup(members);
    }

    /// <summary>No longer belongs to the caravan and can be reached again.</summary>
    public static void Leave(Resident member)
    {
        member.CaravanId = 0;
        member.IsEscort = false;
        member.IsTravelling = false;
    }

    private static void Trade(GameState game, Caravan caravan, List<Resident> members)
    {
        Neighbor neighbor = game.FindNeighbor(caravan.Plan.NeighborId)!;
        if (neighbor.IsAbandoned)
        {
            game.AddNews(new CaravanFoundRuin(neighbor.Name));
            SetOff(game, caravan, members, CaravanState.Returning);
            return;
        }
        float points = caravan.Plan.IsGift ? CaravanTrade.GetGiftPoints(neighbor, caravan.Plan.Load.Select(g => g with { Amount = Math.Min(g.Amount, caravan.Cargo[g.Resource]) }).ToList()) : 0;
        CaravanResult result = CaravanTrade.Exchange(neighbor, caravan.Plan, caravan.Cargo, game.Date, game.GetStanding(neighbor));
        neighbor.ChangeRelation(points + CaravanTrade.GetTradePoints(result));
        neighbor.Vassalage?.ChangeLoyalty(points * Realms.RealmBehavior.GiftLoyalty);
        NeighborBehavior.Remember(game, neighbor);
        game.AddNews(new CaravanTraded(neighbor.Name, result, caravan.Plan.IsGift));
        SetOff(game, caravan, members, CaravanState.Resting);
        caravan.WaitTicks = RestTicks;
    }

    /// <summary>Everything left goes to storage, and the people return to work.</summary>
    private static void Disband(GameState game, Caravan caravan)
    {
        foreach (Goods goods in caravan.Cargo.Contents.Concat(caravan.Provisions.Contents)) game.Stock.Add(goods);
        foreach (Resident member in MembersOf(game, caravan).ToList())
        {
            Leave(member);
            ResidentBehavior.Release(member);
        }
        foreach (Squad squad in game.Squads.Where(s => s.CaravanId == caravan.Id)) SquadBehavior.EndEscort(game, squad, caravan.Route[0]);
        game.RemoveCaravan(caravan);
    }

    private static bool IsThere(GameState game, Caravan caravan, Resident member)
    {
        if (member.NextTile is not null) return false;
        if (caravan.State == CaravanState.Outbound) return game.FindNeighbor(caravan.Plan.NeighborId)!.DistanceTo(member.Tile) <= ArrivalRange;
        return Fighting.Distance(member.Tile, caravan.Route[0]) <= ArrivalRange || StorageAccess(game).Contains(member.Tile);
    }

    /// <summary>Everyone walks the same number of tiles and thus stays in line.</summary>
    private static void GoOn(GameState game, Caravan caravan, Resident member)
    {
        IReadOnlyList<TilePos> route = caravan.Route;
        bool isOutbound = caravan.State == CaravanState.Outbound;
        int slot = GetSlot(game, caravan, member), last = route.Count - 1;
        int goal = Math.Clamp(isOutbound ? last - Math.Min(MembersOf(game, caravan).Count() - 1 - slot, ArrivalRange - 1) : Math.Min(slot, ArrivalRange), 0, last);
        RouteWalk.GoOn(game, member, route, goal, NearRoute, () => isOutbound
            ? game.FindNeighbor(caravan.Plan.NeighborId)!.Square.ToList()
            : [route[goal], .. StorageAccess(game)]);
    }

    /// <summary>Place in the line, the escorts walk at the back.</summary>
    private static int GetSlot(GameState game, Caravan caravan, Resident member) =>
        MembersOf(game, caravan).OrderBy(m => m.IsEscort).TakeWhile(m => m != member).Count();

    private static List<TilePos>? FindRoute(GameState game, Structure post, Neighbor neighbor)
    {
        foreach (TilePos door in post.AccessTiles.Where(game.Map.IsWalkable))
        {
            if (game.Pathfinder.FindPath(door, neighbor.Square.ToList()) is { } path) return [door, .. path];
        }
        return null;
    }

    /// <summary>Preferably healthy people without a job nearby. The successor stays in the village.</summary>
    private static IEnumerable<Resident> FindCandidates(GameState game, Structure post) => game.Residents
        .Where(r => r is { IsLeader: false, IsWounded: false, Soldier: SoldierKind.None, SquadId: 0, CaravanId: 0, CampaignId: 0, IsLevy: false }
            && r != game.Successor && r.Health >= Fighting.WoundedBelow)
        .OrderBy(r => r.Traits.Contains(Trait.Sickly))
        .ThenBy(r => r.EmployerId is not null)
        .ThenBy(r => post.DistanceTo(r.Tile))
        .ThenBy(r => r.Id);

    public static int DaysUntilWinter(GameDate date) =>
        (int)Season.Winter * GameDate.DaysPerSeason - (int)(date.Tick % GameDate.TicksPerYear / GameDate.TicksPerDay);

    private static bool HasDuplicates(IReadOnlyList<Goods> goods) => goods.Select(g => g.Resource).Distinct().Count() != goods.Count;

    private static List<TilePos> StorageAccess(GameState game) =>
        game.Map.Structures.Where(s => s.Kind == StructureKind.Storage && s.IsBuilt).SelectMany(s => s.AccessTiles).ToList();
}
