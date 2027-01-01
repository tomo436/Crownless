using System.Text.Json.Nodes;
using Crownless.Simulation.Combat;
using Crownless.Simulation.Economy;
using Crownless.Simulation.Neighbors;
using Crownless.Simulation.People;
using Crownless.Simulation.Realms;
using Crownless.Simulation.Saving;
using Crownless.Simulation.Time;
using Crownless.Simulation.World;
using Xunit;

namespace Crownless.Simulation.Tests;

/// <summary>Refused tribute, revolts, stationed squads and troops as tribute.</summary>
public class UnrestTests
{
    private static readonly Lazy<string> World = new(() => SaveSerializer.Serialize(GameState.NewGame(42)));

    /// <summary>16 people are stationed at the nearest village, which belongs to you. The march takes time, so it happens only once for all tests.</summary>
    private static readonly Lazy<string> Garrison = new(() =>
    {
        (GameState game, Neighbor village) = Start(17);
        game.CallMilitia();
        Assert.Equal(CampaignProblem.None, game.SendCampaign(village, game.Squads.Select(s => s.Id).ToArray()));
        while (game.Campaigns[0].State != CampaignState.Camping) game.Advance();
        Assert.Contains(new CampaignArrived(village.Name, IsGarrison: true), game.TakeNews());
        return SaveSerializer.Serialize(game);
    });

    /// <summary>The nearest village that is large enough for these tests.</summary>
    private static Neighbor Nearest(GameState game) => game.Neighbors.Where(n => n.HouseCount * Neighbor.ResidentsPerHouse >= 32).MinBy(n => (game.GetTravelDays(n), n.Id))!;

    private static (GameState Game, Neighbor Vassal) Start(int residents = 4)
    {
        GameState game = SaveSerializer.Deserialize(World.Value);
        game.Stock[Resource.Bread] = 5000;
        while (game.Residents.Count < residents) game.AddResident(StartingVillage.CreatePerson(game, game.Leader!.Tile));
        Neighbor village = Nearest(game);
        RealmBehavior.Subjugate(game, village);
        village.Residents = 28;
        village.Stock[Resource.Bread] = 1000;
        game.TakeNews();
        return (game, village);
    }

    private static (GameState Game, Campaign Campaign, Neighbor Vassal) StartGarrison(int residents = 28)
    {
        GameState game = SaveSerializer.Deserialize(Garrison.Value);
        Neighbor village = game.Vassals.Single();
        village.Residents = Math.Min(residents, village.HouseCount * Neighbor.ResidentsPerHouse);
        return (game, game.Campaigns[0], village);
    }

    private static List<News> RunTicks(GameState game, int ticks)
    {
        var news = new List<News>();
        for (int i = 0; i < ticks; i++)
        {
            game.Advance();
            news.AddRange(game.TakeNews());
        }
        return news;
    }

    private static List<News> Run(GameState game, int days) => RunTicks(game, days * GameDate.TicksPerDay);

    private static List<News> Fight(GameState game, Neighbor village)
    {
        var news = new List<News>();
        for (int i = 0; i < 1500 && village.Battle is not null; i++)
        {
            game.Advance();
            news.AddRange(game.TakeNews());
        }
        Assert.Null(village.Battle);
        return news;
    }

    /// <summary>Until shortly before the first day of summer, when payment is due.</summary>
    private static void RunToTribute(GameState game)
    {
        while (game.Date.Tick < GameDate.TicksPerSeason - 1) game.Advance();
        game.TakeNews();
    }

    [Theory]
    [InlineData(24.9f, false)]
    [InlineData(27f, true)]
    public void DisloyalVassalsPayNothing(float loyalty, bool pays)
    {
        (GameState game, Neighbor village) = Start();
        game.SetTribute(village, TributeLevel.Low, TributeLevel.Low, TributeLevel.Medium);
        RunToTribute(game);
        village.Vassalage!.Loyalty = loyalty;
        village.Vassalage.KnownUnrest = village.Vassalage.Unrest;
        int gold = game.Stock[Resource.Gold];
        List<News> news = RunTicks(game, 1);
        Assert.Equal(pays, news.OfType<TributeReceived>().Any());
        Assert.Equal(pays, news.OfType<LevyArrived>().Any());
        Assert.Equal(!pays, news.OfType<TributeRefused>().Any(n => n.Villages.Single() == village.Name));
        Assert.Equal(pays, game.Stock[Resource.Gold] > gold);
    }

    [Fact]
    public void UnrestIsAnnouncedOnce()
    {
        (GameState game, Neighbor village) = Start();
        game.SetTribute(village, TributeLevel.None, TributeLevel.None);
        village.Vassalage!.Loyalty = 20;
        Assert.Single(Run(game, 3).OfType<VassalUnrest>(), new VassalUnrest(village.Name, Unrest.Refusing));
        village.Vassalage.Loyalty = 40;
        Run(game, 1);
        village.Vassalage.Loyalty = 5;
        Assert.Contains(new VassalUnrest(village.Name, Unrest.Rebellious), Run(game, 1));
    }

    [Fact]
    public void OnlyVeryDisloyalVassalsRevoltAndNotInWinter()
    {
        (GameState game, Neighbor village) = Start();
        Assert.Equal(0, game.GetRevoltChance(village));
        village.Vassalage!.Loyalty = 10;
        Assert.Equal(0, game.GetRevoltChance(village));
        village.Vassalage.Loyalty = 9;
        Assert.Equal(10, game.GetRevoltChance(village));

        village.Vassalage.Loyalty = 90;
        while (game.Date.Season != Season.Winter) game.Advance();
        game.TakeNews();
        for (int i = 0; i < 9; i++)
        {
            village.Vassalage.Loyalty = 0;
            Assert.DoesNotContain(Run(game, 1), n => n is VassalFreed);
        }
        Assert.Single(game.Vassals);
    }

    [Fact]
    public void AVillageWithoutGuardsFreesItself()
    {
        (GameState game, Neighbor village) = Start();
        Neighbor other = game.Neighbors.First(n => n != village);
        RealmBehavior.Subjugate(game, other);
        game.SetTribute(village, TributeLevel.High, TributeLevel.High);
        game.TakeNews();
        village.Relation = 50;
        var news = new List<News>();
        for (int i = 0; i < 29 && village.Vassalage is { } bond; i++)
        {
            bond.Loyalty = 5;
            news.AddRange(Run(game, 1));
        }
        Assert.Null(village.Vassalage);
        Assert.Contains(new VassalFreed(village.Name, 0), news);
        Assert.InRange(village.Relation, 29, 35);
        Assert.True(other.Vassalage!.Loyalty < 28);
        Assert.Equal(NegotiationProblem.TooSoon, game.CheckNegotiation(village));
        Assert.NotNull(game.Realm);
    }

    [Fact]
    public void GuardsStayAllYearAndEatFromTheVillage()
    {
        (GameState game, Campaign campaign, Neighbor village) = StartGarrison();
        Assert.True(game.IsGarrison(campaign));
        Assert.Equal(16, game.GetGuards(village).Count());
        int provisions = campaign.Provisions.Food;
        village.Stock[Resource.Bread] = 5000;
        for (int i = 0; i < 40; i++)
        {
            village.Vassalage!.Loyalty = 50;
            Assert.DoesNotContain(Run(game, 1), n => n is CampaignTurnsBack);
        }
        Assert.Equal(CampaignState.Camping, campaign.State);
        // An animal could get the leader alone in the village, the guard has to be complete.
        Assert.Equal(16, game.GetMembers(campaign).Count());
        Assert.InRange(campaign.Provisions.Food, provisions - 16, provisions);
        Assert.All(game.GetMembers(campaign), m => Assert.True(m.Satiety > 20 && m.Warmth > 50));

        Assert.True(game.TryEnd(campaign));
        for (int i = 0; i < 20 && game.Campaigns.Count > 0; i++) Run(game, 1);
        Assert.Empty(game.Campaigns);
        Assert.InRange(game.Residents.Count(r => !r.IsLeader), 16, 17);
    }

    [Fact]
    public void GuardsGoHomeBeforeTheyStarve()
    {
        (GameState game, Campaign campaign, Neighbor village) = StartGarrison();
        var news = new List<News>();
        for (int i = 0; i < 12 * GameDate.TicksPerDay && campaign.State == CampaignState.Camping; i++)
        {
            foreach (Resource food in new[] { Resource.Bread, Resource.Meat, Resource.Grain }) village.Stock[food] = 0;
            village.HungryDays = 0;
            village.Residents = 28;
            game.Advance();
            news.AddRange(game.TakeNews());
        }
        Assert.Contains(new CampaignTurnsBack(village.Name, TurnBackReason.Provisions), news);
        Assert.True(game.GetDaysOfFood(campaign) >= game.GetTravelDays(village) - 1);
    }

    [Fact]
    public void RecoveredGuardsServeAgain()
    {
        (GameState game, Campaign campaign, Neighbor village) = StartGarrison();
        Resident guard = game.GetGuards(village).First();
        guard.Health = 20;
        Fighting.Wound(game, guard);
        Assert.Equal(15, game.GetGuards(village).Count());
        guard.Health = 100;
        RunTicks(game, 5);
        Assert.False(guard.IsWounded);
        Assert.Contains(guard, game.GetGuards(village));
        Assert.False(guard.IsTravelling);
        Assert.Equal(campaign.Id, game.Squads.First(s => s.Id == guard.SquadId).CampaignId);
    }

    [Fact]
    public void GuardsProtectAgainstBandits()
    {
        (GameState game, _, Neighbor village) = StartGarrison();
        village.Stock[Resource.Swords] = village.Stock[Resource.Bows] = 0;
        village.Vassalage!.Loyalty = 40;
        double alone = NeighborRaids.GetDefense(village);
        NeighborRaids.Raid(game, village, (int)alone + 10);
        NeighborRaided raid = game.TakeNews().OfType<NeighborRaided>().Single();
        Assert.True(raid is { WasRepelled: true, HadHelp: true });
        Assert.Equal(45, village.Vassalage.Loyalty);

        NeighborRaids.Raid(game, village, 60);
        raid = game.TakeNews().OfType<NeighborRaided>().Single();
        Assert.False(raid.WasRepelled);
        Assert.Equal(45, village.Vassalage.Loyalty);
        Assert.All(game.GetMembers(game.Campaigns[0]), m => Assert.True(m.Health > 0));
    }

    [Fact]
    public void GuardsLowerTheRisk()
    {
        (GameState game, Campaign campaign, Neighbor village) = StartGarrison();
        village.Vassalage!.Loyalty = 5;
        Assert.Equal(2, game.GetRevoltChance(village));
        foreach (Resident member in game.GetMembers(campaign).Skip(4).ToList()) game.RemoveResident(member);
        Assert.InRange(game.GetRevoltChance(village), 3, 9);
    }

    [Fact]
    public void ACrushedRevoltKeepsTheVassal()
    {
        (GameState game, Campaign campaign, Neighbor village) = StartGarrison(residents: 12);
        village.Stock[Resource.Swords] = village.Stock[Resource.Bows] = 0;
        village.Vassalage!.Loyalty = 0;
        float reputation = game.Reputation;
        Dictionary<int, float> relations = game.Neighbors.ToDictionary(n => n.Id, n => n.Relation);
        RevoltBehavior.Revolt(game, village);
        Assert.True(village.Battle is { IsRevolt: true });
        Assert.Contains(new RevoltStarted(village.Name, 3), game.TakeNews());
        Assert.All(game.Squads, s => Assert.Equal(SquadOrder.Attack, s.Order));
        Assert.False(game.TryReleaseVassal(village));
        Assert.Equal(OrderResult.Ok, game.AttackVillage(campaign));

        List<News> news = Fight(game, village);
        Assert.Contains(new RevoltCrushed(village.Name), news);
        Assert.DoesNotContain(news, n => n is VillageDefeated or VillageAttacked);
        Assert.InRange(village.Vassalage!.Loyalty, 29, 31);
        Assert.Equal(reputation, game.Reputation, 1f);
        Assert.All(game.Neighbors.Where(n => n != village), n => Assert.Equal(relations[n.Id], n.Relation, 1f));
        Assert.Equal(CampaignState.Camping, campaign.State);
        Assert.False(game.TrySettle(campaign, Settlement.Plunder, false));
        Run(game, 1);
        Assert.Empty(game.Defenders);
    }

    [Fact]
    public void ALostRevoltFreesTheVillage()
    {
        (GameState game, Campaign campaign, Neighbor village) = StartGarrison(residents: 60);
        village.Stock[Resource.Swords] = 15;
        foreach (Resident member in game.GetMembers(campaign).Skip(3).ToList()) game.RemoveResident(member);
        RunTicks(game, 1);
        RevoltBehavior.Revolt(game, village);
        List<News> news = Fight(game, village);
        VassalFreed freed = news.OfType<VassalFreed>().Single();
        Assert.Equal(game.Captives.Count(c => c.IsOurs), freed.Captured);
        Assert.Null(village.Vassalage);
        Assert.DoesNotContain(news, n => n is VillageHeldOut);
    }

    [Fact]
    public void LeavingDuringARevoltGivesTheVillageUp()
    {
        (GameState game, Campaign campaign, Neighbor village) = StartGarrison();
        RevoltBehavior.Revolt(game, village);
        Assert.True(game.TryEnd(campaign));
        Assert.Null(village.Vassalage);
        Assert.Null(village.Battle);
        Assert.Contains(game.TakeNews(), n => n is VassalFreed);
    }

    [Theory]
    [InlineData(TributeLevel.Low, 1)]
    [InlineData(TributeLevel.Medium, 3)]
    [InlineData(TributeLevel.High, 4)]
    public void TroopsServeFromTributeDayUntilWinter(TributeLevel level, int count)
    {
        (GameState game, Neighbor village) = Start();
        game.SetTribute(village, TributeLevel.None, TributeLevel.None, level);
        RunToTribute(game);
        village.Residents = 28;
        village.Stock[Resource.Swords] = 1;
        village.Stock[Resource.Bows] = 1;
        village.Vassalage!.Loyalty = 90;
        Assert.Equal(count, game.GetLevySize(village));
        Assert.Contains(new LevyArrived(village.Name, count), RunTicks(game, 1));
        Assert.Equal((4, 4 + count), (game.Villagers, game.Residents.Count));
        Assert.Equal(4, game.Chronicle.MostResidents);
        List<Resident> levies = game.GetLevies(village).ToList();
        Assert.Contains(levies, l => l.Weapon == Weapon.Sword);
        Squad squad = Assert.Single(game.Squads);
        Assert.Equal(village.Id, squad.VassalId);
        Assert.Equal(count, game.GetMembers(squad).Count());

        Run(game, 3);
        Assert.All(levies, l => Assert.Null(l.EmployerId));
        Assert.All(levies, l => Assert.True(Fighting.Distance(l.Tile, squad.Position) <= 8));
        Assert.Throws<ArgumentException>(() => game.NameSuccessor(levies[0]));
        // The alarm only calls your own people.
        game.CallMilitia();
        Assert.Equal(count, game.GetMembers(squad).Count());

        game.Stock[Resource.Coal] = 500;
        var news = new List<News>();
        while (game.Date.Season != Season.Winter) news.AddRange(RunTicks(game, 10));
        news.AddRange(RunTicks(game, 10));
        Assert.Equal(4, game.Residents.Count);
        Assert.Contains(news, n => n is LevyWentHome home && home.Village == village.Name);
    }

    [Fact]
    public void SmallVillagesKeepTheirLastPeople()
    {
        (GameState game, Neighbor village) = Start();
        game.SetTribute(village, TributeLevel.None, TributeLevel.None, TributeLevel.High);
        village.Residents = 8;
        Assert.Equal(0, game.GetLevySize(village));
        village.Residents = 9;
        Assert.Equal(1, game.GetLevySize(village));
    }

    private static (GameState Game, Neighbor Vassal, List<Resident> Levies) WithLevies(int residents = 4)
    {
        (GameState game, Neighbor village) = Start(residents);
        game.SetTribute(village, TributeLevel.None, TributeLevel.None, TributeLevel.High);
        village.Vassalage!.Loyalty = 60;
        LevyBehavior.Muster(game, village);
        game.TakeNews();
        return (game, village, game.GetLevies(village).ToList());
    }

    [Fact]
    public void FallenTroopsAngerTheirVillageButNotOurs()
    {
        (GameState game, Neighbor village, List<Resident> levies) = WithLevies();
        float relation = village.Relation;
        game.Advance();
        float mood = game.Leader!.Contentment;
        levies[0].Health = 0;
        game.Advance();
        Assert.Contains(new LevyFallen(levies[0].Name, village.Name), game.TakeNews());
        Assert.Equal((56, relation - 2), (village.Vassalage!.Loyalty, village.Relation));
        Assert.Equal(mood, game.Leader.Contentment, 1f);
    }

    [Fact]
    public void WoundedTroopsReturnToTheirSquad()
    {
        (GameState game, _, List<Resident> levies) = WithLevies();
        levies[0].Weapon = Weapon.Sword;
        levies[0].Health = 20;
        Fighting.Wound(game, levies[0]);
        Assert.Equal(0, levies[0].SquadId);
        RunTicks(game, 20);
        Assert.Equal(0, levies[0].SquadId);
        levies[0].Health = 100;
        RunTicks(game, 20);
        Assert.Equal((levies[1].SquadId, Weapon.Sword), (levies[0].SquadId, levies[0].Weapon));
    }

    [Fact]
    public void TroopsGoHomeWhenDismissedOrFreed()
    {
        (GameState game, Neighbor village, _) = WithLevies();
        int residents = village.Residents;
        game.Dismiss(game.Squads.Single());
        Assert.Contains(new LevyWentHome(village.Name, 4), game.TakeNews());
        Assert.Equal((4, 0, residents + 4), (game.Residents.Count, game.Squads.Count, village.Residents));

        (game, village, _) = WithLevies();
        game.TryReleaseVassal(village);
        RunTicks(game, 10);
        Assert.Equal(4, game.Residents.Count);
    }

    [Fact]
    public void TroopsOfAnAbandonedVillageStay()
    {
        (GameState game, Neighbor village, List<Resident> levies) = WithLevies();
        village.Residents = 0;
        List<News> news = RunTicks(game, 20);
        Assert.Contains(new LevyStayed(village.Name, 4), news);
        Assert.Equal(8, game.Villagers);
        Assert.Empty(game.Squads);
        Assert.All(levies, l => Assert.False(l.IsLevy));
    }

    [Fact]
    public void TroopsMarchWithACampaignButNotAgainstTheirOwnVillage()
    {
        (GameState game, Neighbor village, List<Resident> levies) = WithLevies();
        Assert.Equal(CampaignProblem.None, game.SendCampaign(village, [game.Squads.Single().Id]));
        for (int i = 0; i < 9 && game.Campaigns[0].State != CampaignState.Camping; i++) Run(game, 1);
        Assert.Equal(4, game.GetGuards(village).Count());
        int residents = village.Residents;
        RevoltBehavior.Revolt(game, village);
        Assert.Equal((4, residents + levies.Count), (game.Residents.Count, village.Residents));
        Assert.Null(village.Vassalage);
        RunTicks(game, 5);
        Assert.Empty(game.Squads);
        Assert.Empty(game.Campaigns);
    }

    [Fact]
    public void SavedUnrestContinuesTheSame()
    {
        (GameState game, _, Neighbor village) = StartGarrison();
        Neighbor other = game.Neighbors.First(n => n != village);
        RealmBehavior.Subjugate(game, other);
        game.SetTribute(other, TributeLevel.High, TributeLevel.None, TributeLevel.High);
        LevyBehavior.Muster(game, other);
        RevoltBehavior.Revolt(game, village);
        RunTicks(game, 50);
        Assert.NotNull(village.Battle);
        GameState loaded = SaveSerializer.Deserialize(SaveSerializer.Serialize(game));
        Assert.Equal(game.GetLevies(other).Count(), loaded.GetLevies(loaded.FindNeighbor(other.Id)!).Count());
        Run(game, 5);
        Run(loaded, 5);
        Assert.Equal(SaveSerializer.Serialize(game), SaveSerializer.Serialize(loaded));
    }

    [Fact]
    public void OldSavesKnowNoTroopsOrRevolts()
    {
        (GameState game, _, _) = StartGarrison();
        JsonNode save = JsonNode.Parse(SaveSerializer.Serialize(game))!;
        save["Version"] = 19;
        foreach (JsonNode? resident in save["Village"]!["Residents"]!.AsArray()) resident!.AsObject().Remove("LevyOf");
        foreach (JsonNode? squad in save["Village"]!["Squads"]!.AsArray()) squad!.AsObject().Remove("VassalId");
        foreach (JsonNode? neighbor in save["Village"]!["Neighbors"]!.AsArray())
        {
            if (neighbor!["Vassalage"] is not JsonObject bond) continue;
            bond.Remove("Troops");
            bond.Remove("KnownUnrest");
        }
        GameState old = SaveSerializer.Deserialize(save.ToJsonString());
        Assert.Equal(TributeLevel.None, old.Vassals.Single().Vassalage!.Troops);
        Assert.All(old.Residents, r => Assert.False(r.IsLevy));
    }

    [Fact]
    public void RejectsInvalidTroopsAndRevolts()
    {
        (GameState game, Neighbor village, _) = WithLevies();
        string saved = SaveSerializer.Serialize(game);
        int index = game.Neighbors.ToList().IndexOf(village);
        void Rejects(Action<JsonNode> change)
        {
            JsonNode save = JsonNode.Parse(saved)!;
            change(save["Village"]!);
            Assert.Throws<SaveFormatException>(() => SaveSerializer.Deserialize(save.ToJsonString()));
        }
        Rejects(v => v["Residents"]![0]!["LevyOf"] = village.Id);
        Rejects(v => v["Residents"]![4]!["LevyOf"] = 0);
        Rejects(v => v["Residents"]![4]!["LevyOf"] = 999);
        Rejects(v => v["Squads"]![0]!["VassalId"] = 0);
        Rejects(v => v["Neighbors"]![index]!["Vassalage"]!["Troops"] = 9);
        Rejects(v => v["Neighbors"]![index]!["Vassalage"]!["KnownUnrest"] = 9);
        Rejects(v => v["Neighbors"]![index == 0 ? 1 : 0]!["Battle"] = JsonNode.Parse("""{"CampaignId":1,"Defenders":3,"IsWon":false,"QuietTicks":0,"IsRevolt":true}"""));
    }
}
