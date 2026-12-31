using System.Text.Json.Nodes;
using Crownless.Simulation.Combat;
using Crownless.Simulation.Economy;
using Crownless.Simulation.Neighbors;
using Crownless.Simulation.People;
using Crownless.Simulation.Saving;
using Crownless.Simulation.Time;
using Crownless.Simulation.World;
using Xunit;

namespace Crownless.Simulation.Tests;

public class CampaignTests
{
    private const int EnoughDays = 25;

    /// <summary>A village with supplies and a militia standing by the fire.</summary>
    private static (GameState Game, Neighbor Village) Start(int residents = 12, int seed = 42)
    {
        GameState game = GameState.NewGame(seed);
        while (game.Residents.Count < residents) game.AddResident(StartingVillage.CreatePerson(game, game.Leader!.Tile));
        game.Stock[Resource.Bread] = 1000;
        game.Stock[Resource.Coal] = 1000;
        game.CallMilitia();
        return (game, Nearest(game));
    }

    private static Neighbor Nearest(GameState game) => game.Neighbors.MinBy(n => (game.GetTravelDays(n), n.Id))!;

    private static int[] AllSquads(GameState game) => game.Squads.Select(s => s.Id).ToArray();

    /// <summary>Simulates until the first campaign has this state, and for null until none is left.</summary>
    private static List<News> RunUntil(GameState game, CampaignState? state)
    {
        var news = new List<News>();
        for (int i = 0; i < EnoughDays * GameDate.TicksPerDay; i++)
        {
            if (game.Campaigns.FirstOrDefault()?.State == state) return news;
            game.Advance();
            news.AddRange(game.TakeNews());
        }
        throw new InvalidOperationException($"The campaign does not reach {state}.");
    }

    private static GameState AtDay(GameState game, int day)
    {
        JsonNode save = JsonNode.Parse(SaveSerializer.Serialize(game))!;
        save["Tick"] = (long)day * GameDate.TicksPerDay;
        return SaveSerializer.Deserialize(save.ToJsonString());
    }

    [Fact]
    public void CampaignCampsAtTheVillageAndComesHome()
    {
        (GameState game, Neighbor village) = Start();
        int[] squads = AllSquads(game);
        int people = game.Residents.Count(r => r.SquadId != 0), food = game.Stock.Food, provisions = game.CountProvisions(village, squads);
        Assert.Equal((int)Math.Ceiling((2 * game.GetTravelDays(village) + Campaign.DaysOfStay) * Needs.MealsPerDay * people), provisions);

        Assert.Equal(CampaignProblem.None, game.SendCampaign(village, squads));
        Assert.Equal(food - provisions, game.Stock.Food);
        Campaign campaign = Assert.Single(game.Campaigns);
        Squad squad = game.Squads[0];
        Assert.Equal(provisions, campaign.Provisions.Food);
        Assert.Equal(CampaignState.Gathering, campaign.State);

        RunUntil(game, CampaignState.Outbound);
        Assert.All(game.GetMembers(campaign), m => Assert.True(m.IsTravelling));
        Assert.Equal(OrderResult.Travelling, game.Send(squad, game.Map.Start));
        Assert.Equal(OrderResult.Travelling, game.Hold(squad));

        long start = game.Date.Tick;
        Assert.Contains(new CampaignArrived(village.Name), RunUntil(game, CampaignState.Camping));
        Assert.InRange((game.Date.Tick - start) / (double)GameDate.TicksPerDay, 0.5, game.GetTravelDays(village) + 0.5);
        Assert.All(game.GetMembers(campaign), m => Assert.False(m.IsTravelling));
        Assert.All(game.GetMembers(campaign), m => Assert.InRange(village.DistanceTo(m.Tile), Neighbor.Radius, Neighbor.Radius + 15));

        // Outside the village the squad listens again but does not go arbitrarily far.
        Assert.Equal(OrderResult.TooFar, game.Send(squad, game.Map.Start));
        TilePos goal = campaign.Route[^12];
        Assert.Equal(OrderResult.Ok, game.Send(squad, goal));
        for (int i = 0; i < 150; i++) game.Advance();
        Assert.All(game.GetMembers(squad), m => Assert.InRange(Fighting.Distance(m.Tile, goal), 0, 4));
        game.Retreat(squad);
        Assert.Equal(campaign.CampSite, squad.Position);

        int left = campaign.Provisions.Food;
        Assert.True(game.TryEnd(campaign));
        Assert.False(game.TryEnd(campaign));
        Assert.Contains(new CampaignReturned(village.Name, people), RunUntil(game, null));
        Assert.InRange(left, 1, provisions);
        Assert.All(game.Residents, r => Assert.Equal((0, false), (r.CampaignId, r.IsTravelling)));
        Assert.All(game.Squads, s => Assert.False(s.IsAway));
        Assert.Equal(people, game.Residents.Count(r => r.SquadId != 0));
        Assert.Equal(OrderResult.Ok, game.Send(squad, game.Map.Start));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(1234)]
    public void EveryVillageIsReachedAndEveryoneTurnsBackInTime(int seed)
    {
        (GameState game, _) = Start(8 * 6 + 1, seed);
        List<int> members = game.Residents.Where(r => r.SquadId != 0).Select(r => r.Id).ToList();
        foreach ((Neighbor village, Squad squad) in game.Neighbors.Zip(game.Squads)) Assert.Equal(CampaignProblem.None, game.SendCampaign(village, [squad.Id]));
        int sent = game.Campaigns.Count;
        Assert.Equal(sent, game.Campaigns.Select(c => c.Id).Distinct().Count());

        var news = new List<News>();
        float hungriest = 100, coldest = 100;
        for (int i = 0; i < EnoughDays * GameDate.TicksPerDay && game.Campaigns.Count > 0; i++)
        {
            game.Advance();
            news.AddRange(game.TakeNews());
            foreach (Resident member in game.Residents.Where(r => r.CampaignId != 0))
            {
                hungriest = Math.Min(hungriest, member.Satiety);
                coldest = Math.Min(coldest, member.Warmth);
            }
        }
        Assert.Empty(game.Campaigns);
        Assert.Equal(sent, news.OfType<CampaignArrived>().Count());
        Assert.Equal(sent, news.OfType<CampaignTurnsBack>().Count(n => n.Reason == TurnBackReason.Provisions));
        Assert.Equal(sent, news.OfType<CampaignReturned>().Count());
        Assert.All(members, id => Assert.Contains(game.Residents, r => r.Id == id));
        Assert.True(hungriest > 20 && coldest > 20, $"Satiety {hungriest:F0}, warmth {coldest:F0}");
    }

    [Fact]
    public void ReasonsNotToSetOff()
    {
        (GameState game, Neighbor village) = Start(20);
        int[] squads = AllSquads(game);
        Assert.Equal(CampaignProblem.NoSquad, game.CheckCampaign(village, []));
        Assert.Equal(CampaignProblem.SquadBusy, game.CheckCampaign(village, [99]));
        Assert.Equal(CampaignProblem.None, game.CheckCampaign(village, squads));

        game.Squads[0].IsRouted = true;
        Assert.Equal(CampaignProblem.SquadBusy, game.CheckCampaign(village, squads));
        game.Squads[0].IsRouted = false;

        game.Stock[Resource.Bread] = game.Stock[Resource.Meat] = 0;
        game.Stock[Resource.Bread] = game.CountProvisions(village, squads) - 1;
        Assert.Equal(CampaignProblem.NotEnoughFood, game.SendCampaign(village, squads));
        Assert.Empty(game.Campaigns);
        game.Stock[Resource.Bread]++;
        Assert.Equal(CampaignProblem.None, game.SendCampaign(village, [squads[0]]));
        Assert.Equal(CampaignProblem.SquadBusy, game.CheckCampaign(village, squads));
    }

    [Fact]
    public void NobodySetsOffShortlyBeforeOrInWinter()
    {
        (GameState game, Neighbor village) = Start();
        int days = 2 * game.GetTravelDays(village) + Campaign.DaysOfStay, winter = (int)Season.Winter * GameDate.DaysPerSeason;
        CampaignProblem Check(int day)
        {
            GameState later = AtDay(game, day);
            return later.CheckCampaign(later.FindNeighbor(village.Id)!, AllSquads(later));
        }
        Assert.Equal(CampaignProblem.None, Check(winter - days));
        Assert.Equal(CampaignProblem.TooLate, Check(winter - days + 1));
        Assert.Equal(CampaignProblem.Winter, Check(winter));
    }

    [Fact]
    public void TurnsBackBeforeWinter()
    {
        (GameState start, Neighbor target) = Start();
        start.SendCampaign(target, AllSquads(start));
        RunUntil(start, CampaignState.Camping);
        int way = start.GetTravelDays(target);
        GameState game = AtDay(start, (int)Season.Winter * GameDate.DaysPerSeason - way);
        Assert.Contains(new CampaignTurnsBack(target.Name, TurnBackReason.Winter), RunUntil(game, CampaignState.Returning));
        RunUntil(game, null);
    }

    [Fact]
    public void CancellingReturnsAllFood()
    {
        (GameState game, Neighbor village) = Start();
        int food = game.Stock.Food;
        game.SendCampaign(village, AllSquads(game));
        Assert.True(game.TryEnd(game.Campaigns[0]));
        Assert.Equal(food, game.Stock.Food);
        Assert.Empty(game.Campaigns);
        Assert.All(game.Squads, s => Assert.False(s.IsAway));
        Assert.All(game.Residents, r => Assert.Equal(0, r.CampaignId));
    }

    [Fact]
    public void CampaignOnTheWayCanBeCalledHome()
    {
        (GameState game, Neighbor village) = Start();
        game.SendCampaign(village, AllSquads(game));
        RunUntil(game, CampaignState.Outbound);
        for (int i = 0; i < 200; i++) game.Advance();
        long start = game.Date.Tick;
        Assert.True(game.TryEnd(game.Campaigns[0]));
        Assert.DoesNotContain(RunUntil(game, null), n => n is CampaignArrived);
        Assert.InRange(game.Date.Tick - start, 50, 500);
    }

    [Fact]
    public void AlarmLeavesTheCampaignAlone()
    {
        (GameState game, Neighbor village) = Start(20);
        Squad away = game.Squads[0];
        game.SendCampaign(village, [away.Id]);
        int people = game.GetMembers(away).Count();
        game.Dismiss(away);
        foreach (Squad home in game.Squads.Skip(1).ToList()) game.Dismiss(home);
        Assert.Equal([away], game.Squads);
        game.CallMilitia();
        Assert.Equal(people, game.GetMembers(away).Count());
        RunUntil(game, CampaignState.Outbound);
        Assert.All(game.GetMembers(game.Campaigns[0]), m => Assert.Null(m.EmployerId));
    }

    [Fact]
    public void WoundedStayWithTheCampaign()
    {
        (GameState game, Neighbor village) = Start();
        game.SendCampaign(village, AllSquads(game));
        RunUntil(game, CampaignState.Camping);
        List<Resident> members = game.GetMembers(game.Campaigns[0]).ToList();
        void Wound(Resident resident)
        {
            resident.Health = 20;
            resident.IsWounded = true;
            SquadBehavior.Lose(game, resident);
        }
        Wound(members[0]);
        for (int i = 0; i < 100; i++) game.Advance();
        Assert.Equal(CampaignState.Camping, game.Campaigns[0].State);
        Assert.True(members[0].IsTravelling);
        Assert.Equal(members.Count, game.GetMembers(game.Campaigns[0]).Count());

        foreach (Resident member in members.Skip(1)) Wound(member);
        Assert.Contains(new CampaignTurnsBack(village.Name, TurnBackReason.Wounded), RunUntil(game, CampaignState.Returning));
        Assert.Contains(new CampaignReturned(village.Name, members.Count), RunUntil(game, null));
        Assert.All(members, m => Assert.Contains(m, game.Residents));
    }

    [Fact]
    public void CampaignIsLostWhenEveryoneDies()
    {
        (GameState game, Neighbor village) = Start();
        game.SendCampaign(village, AllSquads(game));
        RunUntil(game, CampaignState.Outbound);
        foreach (Resident member in game.GetMembers(game.Campaigns[0]).ToList()) member.Health = 0;
        Assert.Contains(new CampaignLost(village.Name), RunUntil(game, null));
        Assert.Empty(game.Squads);
    }

    [Theory]
    [InlineData(CampaignState.Gathering)]
    [InlineData(CampaignState.Outbound)]
    [InlineData(CampaignState.Camping)]
    [InlineData(CampaignState.Returning)]
    public void SavedCampaignContinuesTheSame(CampaignState state)
    {
        (GameState game, Neighbor village) = Start();
        game.SendCampaign(village, AllSquads(game));
        if (state == CampaignState.Returning)
        {
            RunUntil(game, CampaignState.Camping);
            game.TryEnd(game.Campaigns[0]);
        }
        RunUntil(game, state);
        for (int i = 0; i < 40; i++) game.Advance();
        game.TakeNews();
        GameState loaded = SaveSerializer.Deserialize(SaveSerializer.Serialize(game));
        Assert.Equal(game.Residents.Select(r => r.IsTravelling), loaded.Residents.Select(r => r.IsTravelling));
        for (int i = 0; i < 600; i++)
        {
            game.Advance();
            loaded.Advance();
        }
        Assert.Equal(SaveSerializer.Serialize(game), SaveSerializer.Serialize(loaded));
    }

    [Fact]
    public void OldSavesHaveFullWildlifeAndNoCampaigns()
    {
        (GameState game, _) = Start();
        JsonNode save = JsonNode.Parse(SaveSerializer.Serialize(game))!;
        save["Version"] = 16;
        save["Village"]!.AsObject().Remove("Campaigns");
        save["Village"]!.AsObject().Remove("Wildlife");
        GameState old = SaveSerializer.Deserialize(save.ToJsonString());
        Assert.Empty(old.Campaigns);
        Assert.All(old.Wildlife.Shares, s => Assert.Equal(1f, s));
    }

    [Fact]
    public void RejectsInvalidCampaigns()
    {
        (GameState game, Neighbor village) = Start();
        game.SendCampaign(village, AllSquads(game));
        string saved = SaveSerializer.Serialize(game);
        void Rejects(Action<JsonNode> change)
        {
            JsonNode save = JsonNode.Parse(saved)!;
            change(save["Village"]!);
            Assert.Throws<SaveFormatException>(() => SaveSerializer.Deserialize(save.ToJsonString()));
        }
        Rejects(v => v["Campaigns"] = null);
        Rejects(v => v["Campaigns"]![0]!["Id"] = 0);
        Rejects(v => v["Campaigns"]![0]!["Id"] = 5);
        Rejects(v => v["Campaigns"]![0]!["NeighborId"] = 999);
        Rejects(v => v["Campaigns"]![0]!["State"] = 9);
        Rejects(v => v["Campaigns"]![0]!["Route"] = new JsonArray());
        Rejects(v => v["Campaigns"]![0]!["Route"] = new JsonArray(-1, 5));
        Rejects(v => v["Squads"]![0]!["CampaignId"] = 0);
        Rejects(v => v["Wildlife"]![0] = 2);
    }
}
