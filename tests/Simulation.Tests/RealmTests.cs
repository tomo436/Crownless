using System.Text.Json.Nodes;
using Crownless.Simulation.Combat;
using Crownless.Simulation.Economy;
using Crownless.Simulation.Neighbors;
using Crownless.Simulation.People;
using Crownless.Simulation.Realms;
using Crownless.Simulation.Saving;
using Crownless.Simulation.Time;
using Crownless.Simulation.Trade;
using Crownless.Simulation.World;
using Xunit;

namespace Crownless.Simulation.Tests;

public class RealmTests
{
    /// <summary>Generating a new world takes time, loading is faster.</summary>
    private static readonly Lazy<string> World = new(() => SaveSerializer.Serialize(GameState.NewGame(42)));

    private static GameState Start(int residents = 4)
    {
        GameState game = SaveSerializer.Deserialize(World.Value);
        game.Stock[Resource.Bread] = 5000;
        while (game.Residents.Count < residents) game.AddResident(StartingVillage.CreatePerson(game, game.Leader!.Tile));
        return game;
    }

    private static Neighbor Nearest(GameState game) => game.Neighbors.MinBy(n => (game.GetTravelDays(n), n.Id))!;

    /// <summary>Puts the leader by the fire of the village.</summary>
    private static void Visit(GameState game, Neighbor village)
    {
        game.Leader!.Tile = village.Square.First(game.Map.IsWalkable);
        game.Leader.Halt();
    }

    private static (GameState Game, Neighbor Vassal) WithVassal(TributeLevel gold = TributeLevel.Low, TributeLevel goods = TributeLevel.Low)
    {
        GameState game = Start();
        Neighbor village = Nearest(game);
        RealmBehavior.Subjugate(game, village);
        game.SetTribute(village, gold, goods);
        game.TakeNews();
        return (game, village);
    }

    private static List<News> Run(GameState game, int days)
    {
        var news = new List<News>();
        for (int i = 0; i < days * GameDate.TicksPerDay; i++)
        {
            game.Advance();
            news.AddRange(game.TakeNews());
        }
        return news;
    }

    /// <summary>A campaign that has just won and may decide.</summary>
    private static (GameState Game, Campaign Campaign, Neighbor Village) Victory()
    {
        GameState game = Start(25);
        game.CallMilitia();
        Neighbor village = Nearest(game);
        game.SendCampaign(village, game.Squads.Select(s => s.Id).ToArray());
        Campaign campaign = game.Campaigns[0];
        while (campaign.State != CampaignState.Camping) game.Advance();
        village.Residents = 12;
        game.AttackVillage(campaign);
        while (village.Battle is { IsWon: false }) game.Advance();
        Assert.NotNull(village.Battle);
        game.TakeNews();
        return (game, campaign, village);
    }

    [Fact]
    public void AllVillagesStartFree()
    {
        GameState game = Start();
        Assert.Null(game.Realm);
        Assert.Empty(game.Vassals);
        Assert.All(game.Neighbors, n => Assert.Empty(game.GetTribute(n)));
    }

    [Fact]
    public void VictoryCanTurnAVillageIntoAVassal()
    {
        (GameState game, Campaign campaign, Neighbor village) = Victory();
        float reputation = game.Reputation;
        Dictionary<int, float> relations = game.Neighbors.ToDictionary(n => n.Id, n => n.Relation);
        int residents = village.Residents, stock = village.Stock.Contents.Sum(g => g.Amount);

        Assert.True(game.TrySettle(campaign, Settlement.Subjugate, takesCaptives: true));
        Assert.Equal(village, Assert.Single(game.Vassals));
        Assert.Equal(RealmBehavior.LoyaltyAfterVictory, village.Vassalage!.Loyalty);
        Assert.Equal(reputation + GameState.SubjugateReputation, game.Reputation);
        Assert.All(game.Neighbors, n => Assert.Equal(relations[n.Id] - (n == village ? 0 : 5), n.Relation));
        // Nobody is abducted and nothing plundered.
        Assert.Empty(game.Captives);
        Assert.Equal((residents, stock), (village.Residents, village.Stock.Contents.Sum(g => g.Amount)));
        Assert.Equal(CampaignState.Returning, campaign.State);

        IReadOnlyList<News> news = game.TakeNews();
        Assert.Contains(new VillageSubjugated(village.Name), news);
        Assert.Contains(new RealmFounded(game.Realm!.Name), news);
        Assert.DoesNotContain(game.Neighbors, n => n.Name == game.Realm.Name);
    }

    [Fact]
    public void OwnVassalsAreNotAttacked()
    {
        (GameState game, Campaign campaign, Neighbor village) = Victory();
        game.TrySettle(campaign, Settlement.Spare, false);
        RealmBehavior.Subjugate(game, village);
        campaign.State = CampaignState.Camping;
        float reputation = game.Reputation;
        Assert.Equal(OrderResult.OwnVassal, game.AttackVillage(campaign));
        Assert.Null(village.Battle);
        Assert.Equal(reputation, game.Reputation);
    }

    [Fact]
    public void SubjugationFreesCaptivesOfBothSides()
    {
        GameState game = Start(6);
        Neighbor village = Nearest(game), other = game.Neighbors.First(n => n != village);
        village.HouseCount = village.Plots.Count;
        Resident ours = game.Residents[1];
        ours.Tile = village.Square.First(game.Map.IsWalkable);
        ours.Halt();
        CaptiveBehavior.Lose(game, village, ours);
        game.AddCaptive(new Captive { Person = StartingVillage.CreatePerson(game, game.Leader!.Tile), NeighborId = village.Id, EndTick = 3000 });
        var stays = new Captive { Person = StartingVillage.CreatePerson(game, game.Leader.Tile), NeighborId = other.Id, EndTick = 3000 };
        game.AddCaptive(stays);
        int residents = village.Residents;

        RealmBehavior.Subjugate(game, village);
        Assert.Equal(stays, Assert.Single(game.Captives));
        Assert.Contains(ours, game.Residents);
        Assert.Equal(residents + 1, village.Residents);
        Assert.Contains(new CaptivesFreed(village.Name, 1), game.TakeNews());
    }

    [Fact]
    public void ConsentDependsOnRelationReputationStrengthAndNeed()
    {
        GameState game = Start(30);
        Neighbor village = Nearest(game);
        village.Residents = 20;
        village.Relation = 70;
        Consent normal = game.GetConsent(village);
        Assert.Equal(normal.Chance, -15 + normal.Relation + normal.Reputation + normal.Charisma + normal.Strength + normal.Need);

        village.Relation = 90;
        Consent friendly = game.GetConsent(village);
        Assert.Equal(16, friendly.Relation - normal.Relation);
        game.Reputation = 75;
        Assert.Equal(10, game.GetConsent(village).Reputation);
        village.LastRaidTick = game.Date.Tick;
        village.HungryDays = 5;
        Assert.Equal(35, game.GetConsent(village).Need);
        village.Residents = 60;
        Assert.True(game.GetConsent(village).Strength < friendly.Strength);

        village.Relation = 5;
        Assert.Equal(0, game.GetConsent(village).Chance);
    }

    [Fact]
    public void StrangersDoNotSubmitAtTheStart()
    {
        GameState game = Start();
        Assert.All(game.Neighbors, n => Assert.Equal(0, game.GetConsent(n).Chance));
        Assert.All(game.Neighbors, n => Assert.Equal(NegotiationProblem.Hopeless, game.CheckNegotiation(n)));
    }

    [Fact]
    public void OnlyTheLeaderOnSiteCanNegotiate()
    {
        GameState game = Start(30);
        Neighbor village = Nearest(game);
        village.Relation = 100;
        game.Reputation = 100;
        Assert.Equal(NegotiationProblem.LeaderAway, game.CheckNegotiation(village));
        Assert.False(game.TryNegotiate(village));
        Assert.Equal(0, village.NextTalkTick);
        Visit(game, village);
        Assert.Equal(NegotiationProblem.None, game.CheckNegotiation(village));
    }

    [Fact]
    public void ConsentMakesALoyalVassalAndRefusalNeedsPatience()
    {
        int accepted = 0;
        for (int i = 0; i < 30; i++)
        {
            GameState game = Start(30);
            Neighbor village = Nearest(game);
            village.Residents = 16;
            village.Relation = 85;
            game.Reputation = 70;
            Visit(game, village);
            for (int skipped = 0; skipped < i; skipped++) game.Random.Next(100);
            float reputation = game.Reputation, other = game.Neighbors.First(n => n != village).Relation;
            game.TakeNews();
            if (game.TryNegotiate(village))
            {
                accepted++;
                Assert.Equal(RealmBehavior.LoyaltyAfterConsent, village.Vassalage!.Loyalty);
                Assert.Contains(new VillageJoined(village.Name), game.TakeNews());
                Assert.Equal((reputation, other), (game.Reputation, game.Neighbors.First(n => n != village).Relation));
                Assert.Equal(NegotiationProblem.AlreadyVassal, game.CheckNegotiation(village));
                continue;
            }
            Assert.Null(game.Realm);
            Assert.Equal(82, village.Relation);
            Assert.Equal(NegotiationProblem.TooSoon, game.CheckNegotiation(village));
            Assert.Equal(RealmBehavior.DaysBetweenTalks, game.Date.DaysUntil(village.NextTalkTick));
        }
        Assert.InRange(accepted, 5, 27);
    }

    [Fact]
    public void TributeIsPaidThreeTimesAYearAndNotInWinter()
    {
        (GameState game, Neighbor village) = WithVassal(TributeLevel.Medium, TributeLevel.Medium);
        village.Vassalage!.Loyalty = 90;
        Assert.Equal(10, game.DaysUntilTribute);
        List<long> days = [];
        for (int day = 1; day <= GameDate.DaysPerYear; day++)
        {
            if (Run(game, 1).OfType<TributeReceived>().SingleOrDefault() is not { } tribute) continue;
            Assert.Equal([village.Name], tribute.Villages);
            days.Add(day);
        }
        Assert.Equal([10, 20, 40], days);
    }

    [Fact]
    public void TributeMovesGoodsFromTheVassalToUs()
    {
        (GameState game, Neighbor village) = WithVassal(TributeLevel.High, TributeLevel.High);
        village.Vassalage!.Loyalty = 90;
        village.Stock[Resource.Gold] = 101;
        foreach (Resource ware in village.Wares.Sells) village.Stock[ware] = 100;
        IReadOnlyList<Goods> tribute = game.GetTribute(village);
        Assert.Contains(new Goods(Resource.Gold, 40), tribute);
        Assert.Equal(village.Wares.Sells.Append(Resource.Gold).Distinct().Order(), tribute.Select(g => g.Resource));
        Assert.All(tribute.Where(g => g.Resource != Resource.Gold), g => Assert.Equal(30, g.Amount));

        // Exactly on the first day of summer, but without anyone working or eating before.
        while (game.DaysUntilTribute > 1 || game.Date.Tick % GameDate.TicksPerDay != GameDate.TicksPerDay - 1) game.Advance();
        int gold = village.Stock[Resource.Gold], ours = game.Stock[Resource.Gold];
        game.TakeNews();
        game.Advance();
        int paid = game.TakeNews().OfType<TributeReceived>().Single().Goods.Single(g => g.Resource == Resource.Gold).Amount;
        Assert.Equal(ours + paid, game.Stock[Resource.Gold]);
        Assert.True(village.Stock[Resource.Gold] < gold);
    }

    [Fact]
    public void WithoutTributeNothingIsPaid()
    {
        (GameState game, Neighbor village) = WithVassal(TributeLevel.None, TributeLevel.None);
        Assert.Empty(game.GetTribute(village));
        Assert.Empty(Run(game, 21).OfType<TributeReceived>());
    }

    [Theory]
    [InlineData(TributeLevel.None, TributeLevel.None, 10)]
    [InlineData(TributeLevel.Low, TributeLevel.Low, 2)]
    [InlineData(TributeLevel.Medium, TributeLevel.Medium, -8)]
    [InlineData(TributeLevel.High, TributeLevel.None, -5)]
    [InlineData(TributeLevel.High, TributeLevel.High, -20)]
    public void LoyaltyFollowsTheTribute(TributeLevel gold, TributeLevel goods, float perYear)
    {
        (GameState game, Neighbor village) = WithVassal(gold, goods);
        Assert.Equal(perYear, game.GetLoyaltyPerYear(village));
        Run(game, 4);
        Assert.Equal(30 + perYear / 10, village.Vassalage!.Loyalty, 0.01f);
        village.HungryDays = 5;
        Assert.Equal(perYear - 20, game.GetLoyaltyPerYear(village));
    }

    [Fact]
    public void RaidsCostLoyaltyOnlyIfTheySucceed()
    {
        (GameState game, Neighbor village) = WithVassal();
        NeighborRaids.Raid(game, village, 0);
        Assert.Equal(30, village.Vassalage!.Loyalty);
        NeighborRaids.Raid(game, village, 50);
        Assert.Equal(25, village.Vassalage.Loyalty);
    }

    [Fact]
    public void GiftsRaiseLoyalty()
    {
        GameState game = Start(10);
        game.Stock[Resource.Wood] = 500;
        Neighbor village = Nearest(game);
        var place = Enumerable.Range(4, 20).Select(x => new TilePos(game.Map.Start.X + x, game.Map.Start.Y + 6)).First(t => game.CheckPlacement(StructureKind.TradingPost, t) == PlacementResult.Ok);
        game.TryBuild(StructureKind.TradingPost, place);
        Structure post = game.Map.Structures.Single(s => s.Kind == StructureKind.TradingPost);
        post.WorkDone = post.Info.BuildWork;
        RealmBehavior.Subjugate(game, village);
        game.SetTribute(village, TributeLevel.None, TributeLevel.None);
        Assert.Equal(CaravanProblem.None, game.SendCaravan(post, new CaravanPlan(village.Id, 1, [new Goods(Resource.Bread, 30)], [], IsGift: true)));
        float before = 0;
        for (int i = 0; i < 9 * GameDate.TicksPerDay && !game.TakeNews().OfType<CaravanTraded>().Any(); i++)
        {
            before = village.Vassalage!.Loyalty;
            game.Advance();
        }
        Assert.True(village.Vassalage!.Loyalty > before + 0.5f);
    }

    [Fact]
    public void VassalsTradeEvenIfTheyDislikeUsAndReportTheirStock()
    {
        (GameState game, Neighbor village) = WithVassal();
        village.Relation = 5;
        Assert.False(village.IsHostile);
        Run(game, 3);
        Assert.Equal(game.Date.Tick, village.LastVisit!.Tick);
        Assert.Equal(village.Stock.Contents, village.LastVisit.Stock.Contents);
    }

    [Fact]
    public void VassalsCanBeReleased()
    {
        (GameState game, Neighbor village) = WithVassal();
        village.Relation = 20;
        float reputation = game.Reputation;
        Assert.True(game.TryReleaseVassal(village));
        Assert.False(game.TryReleaseVassal(village));
        Assert.Empty(game.Vassals);
        Assert.Equal((30, reputation + 2), (village.Relation, game.Reputation));
        Assert.Equal(NegotiationProblem.TooSoon, game.CheckNegotiation(village));
        // The realm keeps its name even without vassals.
        Assert.NotNull(game.Realm);
        Assert.Empty(Run(game, 11).OfType<TributeReceived>());
    }

    [Fact]
    public void AbandonedVassalsLeaveTheRealm()
    {
        (GameState game, Neighbor village) = WithVassal();
        village.Residents = 0;
        Run(game, 1);
        Assert.Empty(game.Vassals);
    }

    [Fact]
    public void TheRealmCanBeRenamed()
    {
        GameState free = Start();
        Assert.False(free.TryRenameRealm("Lionford", 1));
        (GameState game, _) = WithVassal();
        Assert.True(game.TryRenameRealm("  Lionford ", 3));
        Assert.Equal(("Lionford", 3), (game.Realm!.Name, game.Realm.Color));
        foreach ((string name, int color) in new[] { ("", 0), ("   ", 0), (new string('x', 21), 0), ("Keep", -1), ("Keep", Realm.Colors) }) Assert.False(game.TryRenameRealm(name, color));
        Assert.Equal("Lionford", game.Realm.Name);
    }

    [Fact]
    public void SavedRealmContinuesTheSame()
    {
        (GameState game, Neighbor village) = WithVassal(TributeLevel.High, TributeLevel.Medium);
        game.Neighbors.First(n => n != village).NextTalkTick = 7000;
        game.TryRenameRealm("Lionford", 4);
        Run(game, 4);
        GameState loaded = SaveSerializer.Deserialize(SaveSerializer.Serialize(game));
        Assert.Equal((TributeLevel.High, TributeLevel.Medium), (loaded.Vassals.Single().Vassalage!.Gold, loaded.Vassals.Single().Vassalage!.Goods));
        Assert.Equal(("Lionford", 4), (loaded.Realm!.Name, loaded.Realm.Color));
        Run(game, 8);
        Run(loaded, 8);
        Assert.Equal(SaveSerializer.Serialize(game), SaveSerializer.Serialize(loaded));
    }

    [Fact]
    public void OldSavesKnowNoRealm()
    {
        JsonNode save = JsonNode.Parse(SaveSerializer.Serialize(Start()))!;
        save["Version"] = 18;
        save["Village"]!.AsObject().Remove("Realm");
        foreach (JsonNode? neighbor in save["Village"]!["Neighbors"]!.AsArray())
        {
            neighbor!.AsObject().Remove("Vassalage");
            neighbor.AsObject().Remove("NextTalkTick");
        }
        GameState old = SaveSerializer.Deserialize(save.ToJsonString());
        Assert.Null(old.Realm);
        Assert.Empty(old.Vassals);
    }

    [Fact]
    public void RejectsInvalidRealms()
    {
        (GameState game, Neighbor village) = WithVassal();
        string saved = SaveSerializer.Serialize(game);
        int index = game.Neighbors.ToList().IndexOf(village);
        void Rejects(Action<JsonNode> change)
        {
            JsonNode save = JsonNode.Parse(saved)!;
            change(save["Village"]!);
            Assert.Throws<SaveFormatException>(() => SaveSerializer.Deserialize(save.ToJsonString()));
        }
        Rejects(v => v["Realm"] = null);
        Rejects(v => v["Realm"]!["Name"] = " ");
        Rejects(v => v["Realm"]!["Name"] = new string('x', 21));
        Rejects(v => v["Realm"]!["Color"] = Realm.Colors);
        Rejects(v => v["Neighbors"]![index]!["Vassalage"]!["Loyalty"] = 101);
        Rejects(v => v["Neighbors"]![index]!["Vassalage"]!["Gold"] = 9);
        Rejects(v => v["Neighbors"]![index]!["NextTalkTick"] = -1);
    }
}
