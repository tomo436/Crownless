using Crownless.Simulation.Economy;
using Crownless.Simulation.Neighbors;
using Crownless.Simulation.People;
using Crownless.Simulation.Realms;
using Crownless.Simulation.Time;
using Crownless.Simulation.Trade;
using Crownless.Simulation.World;

namespace Crownless.Simulation.Combat;

/// <summary>Leads squads with provisions to a foreign village and back home.</summary>
internal static class CampaignBehavior
{
    /// <summary>After that everyone leaves, even if someone is missing. Stragglers catch up.</summary>
    private const int GatherTicks = GameDate.TicksPerDay;

    private const float HungryBelow = 40f;
    private const int RestingTicks = 100;

    // Distances in tiles
    private const int GathersWithin = 8;
    private const int ArrivalRange = 5;

    /// <summary>How far from the village border the camp is set up.</summary>
    private const int CampDistance = 3;

    /// <summary>Squads take orders up to this distance from the camp.</summary>
    public const int OrderRange = 45;

    /// <summary>Within this distance of the camp, people always return to the stored route first.</summary>
    private const int NearRoute = OrderRange + ArrivalRange;

    /// <summary>Everyone walks in line with this spacing.</summary>
    private const int TicksBetweenMembers = 3;

    public static CampaignProblem Check(GameState game, Neighbor neighbor, IReadOnlyCollection<int> squadIds)
    {
        if (squadIds.Count == 0) return CampaignProblem.NoSquad;
        if (squadIds.Any(id => game.FindSquad(id) is not { IsRouted: false, IsAway: false } squad || game.IsGuest(squad) || !SquadBehavior.MembersOf(game, squad).Any())) return CampaignProblem.SquadBusy;
        if (neighbor.IsAbandoned) return CampaignProblem.Abandoned;
        if (game.Date.Season == Season.Winter) return CampaignProblem.Winter;
        // With a vassal the squad can also spend the winter, and nobody leaves an ally in the lurch.
        int days = !IsHost(game, neighbor) ? CountDays(game, neighbor) : NeighborBehavior.GetTravelDays(game, neighbor);
        if (days > CaravanBehavior.DaysUntilWinter(game.Date)) return CampaignProblem.TooLate;
        return game.Stock.Food < CountProvisions(game, neighbor, CountPeople(game, squadIds)) ? CampaignProblem.NotEnoughFood : CampaignProblem.None;
    }

    public static int CountPeople(GameState game, IReadOnlyCollection<int> squadIds) => game.Residents.Count(r => r.SquadId != 0 && squadIds.Contains(r.SquadId));

    /// <summary>Meals for the journey and several days on site. Leftovers return to storage.</summary>
    public static int CountProvisions(GameState game, Neighbor neighbor, int people) => (int)Math.Ceiling(CountDays(game, neighbor) * Needs.MealsPerDay * people);

    public static float GetDaysOfFood(GameState game, Campaign campaign) =>
        (campaign.Provisions.Food + campaign.Cargo.Food) / (Needs.MealsPerDay * Math.Max(1, MembersOf(game, campaign).Count() + game.Captives.Count(c => c.CampaignId == campaign.Id)));

    /// <summary>Provisions first, then loot.</summary>
    public static bool TryTakeMeal(Campaign campaign) => campaign.Provisions.TryTakeMeal() || campaign.Cargo.TryTakeMeal();

    public static CampaignProblem Send(GameState game, Neighbor neighbor, IReadOnlyCollection<int> squadIds)
    {
        CampaignProblem problem = Check(game, neighbor, squadIds);
        if (problem != CampaignProblem.None) return problem;
        if (FindRoute(game, neighbor) is not { } route) return CampaignProblem.Unreachable;

        int id = FindFreeId(game);
        var campaign = new Campaign { Id = id, NeighborId = neighbor.Id, Route = route, WaitTicks = GatherTicks };
        for (int i = CountProvisions(game, neighbor, CountPeople(game, squadIds)); i > 0; i--)
        {
            Resource meal = game.Stock[Resource.Meat] > game.Stock[Resource.Bread] ? Resource.Meat : Resource.Bread;
            game.Stock[meal]--;
            campaign.Provisions[meal]++;
        }
        game.AddCampaign(campaign);
        foreach (Squad squad in game.Squads.Where(s => squadIds.Contains(s.Id)))
        {
            squad.CampaignId = id;
            foreach (Resident member in SquadBehavior.MembersOf(game, squad)) member.CampaignId = id;
            SquadBehavior.Station(game, squad, route[0]);
        }
        return CampaignProblem.None;
    }

    /// <summary>Escorts ransomed people home. The village gives them food for the journey.</summary>
    public static Campaign? StartJourneyHome(GameState game, Neighbor from)
    {
        if (FindRoute(game, from) is not { } route) return null;
        var journey = new Campaign { Id = FindFreeId(game), NeighborId = from.Id, Route = route, State = CampaignState.Returning };
        journey.Provisions[Resource.Bread] = CountProvisions(game, from, people: 1);
        game.AddCampaign(journey);
        return journey;
    }

    private static int FindFreeId(GameState game)
    {
        int id = 1;
        while (game.FindCampaign(id) is not null) id++;
        return id;
    }

    /// <summary>Cancels the campaign if nobody has left yet, otherwise calls it home.</summary>
    /// <returns>False if it is already on the way back.</returns>
    public static bool TryEnd(GameState game, Campaign campaign)
    {
        if (campaign.State == CampaignState.Returning) return false;
        if (campaign.State == CampaignState.Gathering) Disband(game, campaign);
        else SetOff(game, campaign, CampaignState.Returning);
        return true;
    }

    public static void Update(GameState game)
    {
        foreach (Campaign campaign in game.Campaigns.ToArray())
        {
            List<Resident> members = MembersOf(game, campaign).ToList();
            if (IsGarrison(game, campaign))
            {
                foreach (Resident member in members.Where(m => m is { SquadId: 0, IsFit: true })) SquadBehavior.RejoinGarrison(game, member);
            }
            foreach (Resident member in members) member.IsTravelling = IsOnRoad(campaign, member);
            switch (campaign.State)
            {
                case CampaignState.Gathering:
                    foreach (Resident wounded in members.Where(m => m.SquadId == 0)) Leave(wounded);
                    members.RemoveAll(m => m.CampaignId == 0);
                    if (members.Count == 0) Disband(game, campaign);
                    else if (--campaign.WaitTicks <= 0 || members.TrueForAll(m => Fighting.Distance(m.Tile, campaign.Route[0]) <= GathersWithin)) SetOff(game, campaign, CampaignState.Outbound);
                    break;
                case var _ when members.Count == 0:
                    game.RemoveCampaign(campaign);
                    game.AddNews(new CampaignLost(NameTarget(game, campaign)));
                    break;
                case CampaignState.Outbound when members.TrueForAll(m => HasArrived(campaign, m)):
                    PitchCamp(game, campaign, members);
                    break;
                case CampaignState.Camping when !BattleBehavior.IsFighting(game, campaign) && FindReasonToLeave(game, campaign, members) is { } reason:
                    game.AddNews(new CampaignTurnsBack(NameTarget(game, campaign), reason));
                    SetOff(game, campaign, CampaignState.Returning);
                    break;
                case CampaignState.Returning when members.TrueForAll(m => HasArrived(campaign, m)):
                    game.AddNews(new CampaignReturned(NameTarget(game, campaign), members.Count));
                    Disband(game, campaign);
                    break;
            }
        }
    }

    /// <summary>On the road only the shared route counts. In the field camp all healthy members follow their squad.</summary>
    /// <returns>True if the resident cannot do anything else this tick.</returns>
    public static bool Advance(GameState game, Resident resident)
    {
        if (resident.CampaignId == 0 || game.FindCampaign(resident.CampaignId) is not { State: not CampaignState.Gathering } campaign) return false;
        // Everyone carries their own provisions.
        if (resident.Satiety < HungryBelow && ((IsGarrison(game, campaign) && game.FindNeighbor(campaign.NeighborId)!.Stock.TryTakeMeal()) || TryTakeMeal(campaign))) resident.Satiety = Needs.Clamp(resident.Satiety + Needs.MealValue);
        if (!IsOnRoad(campaign, resident)) return false;

        if (resident.NextTile is not null)
        {
            if (Movement.Advance(resident) && resident.NextTile is not null) Movement.BeginStep(game.Map, resident);
        }
        else if (resident.WaitTicks > 0) resident.WaitTicks--;
        else if (campaign.State == CampaignState.Camping) RestAtCamp(game, campaign, resident);
        else
        {
            resident.Activity = Activity.Marching;
            if (!HasArrived(campaign, resident)) GoOn(game, campaign, resident);
        }
        return true;
    }

    /// <summary>Whether this village feeds your squads: vassals always do, allies while they need help.</summary>
    private static bool IsHost(GameState game, Neighbor village) => village.Vassalage is not null || PleaBehavior.IsNeeded(game, village);

    /// <summary>Whether it is stationed with a vassal or an ally in need. The village then feeds it, and it stays until you call it home or the danger is over.</summary>
    public static bool IsGarrison(GameState game, Campaign campaign) =>
        campaign.State == CampaignState.Camping && game.FindNeighbor(campaign.NeighborId) is { Battle: null } village && IsHost(game, village);

    public static IEnumerable<Resident> MembersOf(GameState game, Campaign campaign) => game.Residents.Where(r => r.CampaignId == campaign.Id);

    /// <summary>Whether nobody can reach this resident right now. The wounded rest in the field camp and no longer belong to a squad.</summary>
    public static bool IsOnRoad(Campaign campaign, Resident member) =>
        campaign.State is CampaignState.Outbound or CampaignState.Returning || (campaign.State == CampaignState.Camping && member.SquadId == 0);

    /// <summary>Whether this resident currently lives on provisions and warms up at the campaign's own fire.</summary>
    public static bool IsAway(GameState game, Resident resident) =>
        resident.CampaignId != 0 && game.FindCampaign(resident.CampaignId) is { State: not CampaignState.Gathering };

    public static void Leave(Resident member)
    {
        member.CampaignId = 0;
        member.IsTravelling = false;
    }

    private static int CountDays(GameState game, Neighbor neighbor) => 2 * NeighborBehavior.GetTravelDays(game, neighbor) + Campaign.DaysOfStay;

    private static string NameTarget(GameState game, Campaign campaign) => game.FindNeighbor(campaign.NeighborId)!.Name;

    private static void SetOff(GameState game, Campaign campaign, CampaignState state)
    {
        if (state == CampaignState.Returning) BattleBehavior.Leave(game, campaign);
        campaign.State = state;
        campaign.WaitTicks = 0;
        TilePos goal = campaign.Route[state == CampaignState.Outbound ? ^1 : 0];
        foreach (Squad squad in SquadsOf(game, campaign)) SquadBehavior.Station(game, squad, goal);
        int slot = 0;
        foreach (Resident member in MembersOf(game, campaign).OrderBy(m => m.SquadId))
        {
            // Anyone in mid-step finishes it, otherwise they would jump back.
            ResidentBehavior.Release(member);
            member.WaitTicks = slot++ * TicksBetweenMembers;
            member.Activity = Activity.Marching;
            member.IsTravelling = true;
        }
        foreach (Captive captive in game.Captives.Where(c => c.CampaignId == campaign.Id)) captive.Person.WaitTicks = slot++ * TicksBetweenMembers;
    }

    private static void PitchCamp(GameState game, Campaign campaign, List<Resident> members)
    {
        campaign.State = CampaignState.Camping;
        foreach (Resident member in members)
        {
            ResidentBehavior.Release(member);
            member.IsTravelling = IsOnRoad(campaign, member);
        }
        foreach (Squad squad in SquadsOf(game, campaign)) SquadBehavior.Station(game, squad, campaign.CampSite);
        game.AddNews(new CampaignArrived(NameTarget(game, campaign), IsGarrison(game, campaign)));
    }

    /// <summary>Turns back in time so that nobody starves on the road or gets caught by winter.</summary>
    private static TurnBackReason? FindReasonToLeave(GameState game, Campaign campaign, List<Resident> members)
    {
        if (members.TrueForAll(m => m.SquadId == 0)) return TurnBackReason.Wounded;
        int way = NeighborBehavior.GetTravelDays(game, game.FindNeighbor(campaign.NeighborId)!);
        bool isGarrison = IsGarrison(game, campaign);
        // Rounded, because three days of food may come out as 3.0000002.
        if (MathF.Round(GetDaysOfFood(game, campaign), 2) <= way && !(isGarrison && game.FindNeighbor(campaign.NeighborId)!.Stock.Food > 0)) return TurnBackReason.Provisions;
        if (isGarrison) return null;
        return game.Date.Season == Season.Winter || CaravanBehavior.DaysUntilWinter(game.Date) <= way ? TurnBackReason.Winter : null;
    }

    /// <summary>Leftover provisions go to storage. The squads then stand ready there.</summary>
    private static void Disband(GameState game, Campaign campaign)
    {
        foreach (Goods goods in campaign.Provisions.Contents.Concat(campaign.Cargo.Contents)) game.Stock.Add(goods);
        if (campaign.Cargo.Contents.Count > 0) game.AddNews(new LootBrought(NameTarget(game, campaign), campaign.Cargo.Contents));
        CaptiveBehavior.Arrive(game, campaign);
        foreach (Resident member in MembersOf(game, campaign).ToList())
        {
            Leave(member);
            ResidentBehavior.Release(member);
        }
        foreach (Squad squad in SquadsOf(game, campaign).ToList())
        {
            squad.CampaignId = 0;
            SquadBehavior.Station(game, squad, campaign.Route[0]);
        }
        game.RemoveCampaign(campaign);
    }

    private static IEnumerable<Squad> SquadsOf(GameState game, Campaign campaign) => game.Squads.Where(s => s.CampaignId == campaign.Id);

    public static bool HasArrived(Campaign campaign, Resident member) => member.NextTile is null
        && Fighting.Distance(member.Tile, campaign.Route[campaign.State == CampaignState.Outbound ? ^1 : 0]) <= ArrivalRange;

    /// <summary>The first ones walk all the way, the others stay a few tiles behind.</summary>
    public static void GoOn(GameState game, Campaign campaign, Resident member)
    {
        int slot = MembersOf(game, campaign).OrderBy(m => m.SquadId).TakeWhile(m => m != member).Count() % ArrivalRange, last = campaign.Route.Count - 1;
        int goal = Math.Clamp(campaign.State == CampaignState.Outbound ? last - slot : slot, 0, last);
        RouteWalk.GoOn(game, member, campaign.Route, goal, NearRoute, () => [campaign.Route[goal]]);
    }

    private static void RestAtCamp(GameState game, Campaign campaign, Resident wounded)
    {
        if (BattleBehavior.IsDown(game, campaign, wounded))
        {
            wounded.Activity = Activity.Down;
            return;
        }
        wounded.Activity = Activity.Resting;
        if (Fighting.Distance(wounded.Tile, campaign.CampSite) > ArrivalRange && Movement.TryStart(game, wounded, [campaign.CampSite])) return;
        wounded.WaitTicks = RestingTicks;
    }

    /// <summary>From the storage to just outside the village.</summary>
    private static List<TilePos>? FindRoute(GameState game, Neighbor neighbor)
    {
        IEnumerable<TilePos> doors = game.Map.Structures.Where(s => s.Kind == StructureKind.Storage && s.IsBuilt).SelectMany(s => s.AccessTiles).Where(game.Map.IsWalkable);
        foreach (TilePos door in doors)
        {
            if (game.Pathfinder.FindPath(door, neighbor.Square.ToList()) is { } path) return [door, .. path.TakeWhile(t => neighbor.DistanceTo(t) > Neighbor.Radius + CampDistance)];
        }
        return null;
    }
}
