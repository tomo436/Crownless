using System.Text.Json.Nodes;
using Crownless.Simulation.Combat;
using Crownless.Simulation.Economy;
using Crownless.Simulation.Neighbors;
using Crownless.Simulation.People;
using Crownless.Simulation.Saving;
using Crownless.Simulation.Time;
using Crownless.Simulation.Trade;
using Crownless.Simulation.World;
using Xunit;

namespace Crownless.Simulation.Tests;

public class BattleTests
{
    /// <summary>24 people in three squads camp outside the nearest village. The march takes time, so it happens only once for all tests.</summary>
    private static readonly Lazy<string> CampSave = new(() =>
    {
        GameState game = GameState.NewGame(42);
        while (game.Residents.Count < 25) game.AddResident(StartingVillage.CreatePerson(game, game.Leader!.Tile));
        game.Stock[Resource.Bread] = 2000;
        game.CallMilitia();
        Neighbor nearest = game.Neighbors.MinBy(n => (game.GetTravelDays(n), n.Id))!;
        game.SendCampaign(nearest, game.Squads.Select(s => s.Id).ToArray());
        while (game.Campaigns[0].State != CampaignState.Camping) game.Advance();
        return SaveSerializer.Serialize(game);
    });

    private static (GameState Game, Campaign Campaign, Neighbor Village) StartAtCamp(int residents = 30, int swords = 2, int bows = 3, int attackers = 24)
    {
        GameState game = SaveSerializer.Deserialize(CampSave.Value);
        Campaign campaign = game.Campaigns[0];
        Neighbor village = game.FindNeighbor(campaign.NeighborId)!;
        foreach (TilePos plot in village.Plots.Skip(village.HouseCount)) game.Map.SetOccupied(WorldMap.GetArea(plot), true);
        village.HouseCount = village.Plots.Count;
        village.Residents = residents;
        village.Stock[Resource.Swords] = swords;
        village.Stock[Resource.Bows] = bows;
        foreach (Resident member in game.GetMembers(campaign).Skip(attackers).ToList()) game.RemoveResident(member);
        game.Advance();
        game.TakeNews();
        return (game, campaign, village);
    }

    private static List<News> Fight(GameState game, Neighbor village)
    {
        var news = new List<News>();
        for (int i = 0; i < 1000; i++)
        {
            game.Advance();
            news.AddRange(game.TakeNews());
            if (village.Battle is not { IsWon: false }) return news;
        }
        throw new InvalidOperationException("The battle does not end.");
    }

    private static List<News> Run(GameState game, int ticks)
    {
        var news = new List<News>();
        for (int i = 0; i < ticks; i++)
        {
            game.Advance();
            news.AddRange(game.TakeNews());
        }
        return news;
    }

    private static List<News> RunHome(GameState game)
    {
        var news = new List<News>();
        for (int i = 0; i < 25 * GameDate.TicksPerDay && game.Campaigns.Count > 0; i++)
        {
            game.Advance();
            news.AddRange(game.TakeNews());
        }
        Assert.Empty(game.Campaigns);
        return news;
    }

    /// <summary>A captive who is already in our village.</summary>
    private static (GameState Game, Captive Captive, Neighbor Home) WithCaptive()
    {
        GameState game = GameState.NewGame(42);
        game.Stock[Resource.Bread] = 1000;
        Neighbor home = game.Neighbors[0];
        home.HouseCount = home.Plots.Count;
        var captive = new Captive { Person = StartingVillage.CreatePerson(game, game.Leader!.Tile), NeighborId = home.Id, EndTick = Captive.MaxDays * GameDate.TicksPerDay };
        game.AddCaptive(captive);
        return (game, captive, home);
    }

    [Theory]
    [InlineData(30, 2, 3, 7)]
    [InlineData(11, 9, 9, 2)]
    [InlineData(40, 0, 0, 10)]
    public void EveryFourthResidentDefendsWithWeaponsFromTheStock(int residents, int swords, int bows, int defenders)
    {
        (GameState game, Campaign campaign, Neighbor village) = StartAtCamp(residents, swords, bows);
        Assert.Equal(defenders, village.Fighters);
        Assert.Equal(OrderResult.Ok, game.AttackVillage(campaign));
        Assert.Equal(defenders, game.Defenders.Count);
        Assert.Equal(Math.Min(swords, defenders), game.Defenders.Count(d => d.Weapon == Weapon.Sword));
        Assert.Equal(Math.Min(bows, defenders - Math.Min(swords, defenders)), game.Defenders.Count(d => d.Weapon == Weapon.Bow));
        Assert.All(game.Defenders, d => Assert.True(village.Contains(d.Tile) && game.Map.IsWalkable(d.Tile) && village.Contains(d.Post) && game.Map.IsWalkable(d.Post)));
        Assert.Contains(new VillageAttacked(village.Name, defenders), game.TakeNews());
        Assert.All(game.Squads, s => Assert.Equal(SquadOrder.Attack, s.Order));
    }

    [Fact]
    public void AttackCostsReputationAndTrustOnce()
    {
        (GameState game, Campaign campaign, Neighbor village) = StartAtCamp();
        float reputation = game.Reputation;
        Dictionary<int, float> before = game.Neighbors.ToDictionary(n => n.Id, n => n.Relation);
        game.AttackVillage(campaign);
        game.AttackVillage(campaign);
        Assert.Equal(reputation + BattleBehavior.AttackReputation, game.Reputation);
        Assert.All(game.Neighbors, n => Assert.Equal(before[n.Id] - (n == village ? 40 : 8), n.Relation));
        Assert.True(village.IsHostile);
        Assert.Equal(7, game.Defenders.Count);
    }

    [Fact]
    public void StrongAttackWinsAndWaitsForTheDecision()
    {
        (GameState game, Campaign campaign, Neighbor village) = StartAtCamp();
        game.AttackVillage(campaign);
        Assert.False(game.TrySettle(campaign, Settlement.Plunder, takesCaptives: true));
        List<News> news = Fight(game, village);
        Assert.Contains(new VillageDefeated(village.Name), news);
        Assert.True(village.Battle!.IsWon);
        // At most two of seven were still standing.
        int down = game.Defenders.Count(d => d.State == DefenderState.Down);
        Assert.True(down + (30 - village.Residents) + game.Defenders.Count(d => d.State == DefenderState.Fleeing) >= 1);
        Assert.InRange(village.Residents, 23, 30);
        Assert.DoesNotContain(game.Defenders, d => d.State == DefenderState.Standing);
        Run(game, 100);
        Assert.NotNull(village.Battle);
        Assert.Equal(CampaignState.Camping, campaign.State);
        Assert.Equal(OrderResult.Unreachable, game.AttackVillage(campaign));
    }

    [Fact]
    public void WeaponsOfFallenDefendersAreTaken()
    {
        (GameState game, Campaign campaign, Neighbor village) = StartAtCamp(30, 7, 0);
        game.AttackVillage(campaign);
        Fight(game, village);
        int taken = campaign.Cargo[Resource.Swords];
        Assert.Equal(7, taken + village.Stock[Resource.Swords]);
        Assert.Equal((30 - village.Residents) + game.Defenders.Count(d => d.State == DefenderState.Down), taken);
    }

    [Fact]
    public void PlunderingBringsLootHomeAndMakesEnemies()
    {
        (GameState game, Campaign campaign, Neighbor village) = StartAtCamp();
        game.AttackVillage(campaign);
        Fight(game, village);
        village.Stock[Resource.Gold] = 60;
        village.Stock[Resource.Bread] = 100;
        float reputation = game.Reputation, mood = village.Mood, other = game.Neighbors.First(n => n != village).Relation;
        IReadOnlyList<Goods> loot = game.GetLoot(campaign);
        Dictionary<Resource, int> before = Enum.GetValues<Resource>().ToDictionary(r => r, r => village.Stock[r]), cargo = Enum.GetValues<Resource>().ToDictionary(r => r, r => campaign.Cargo[r]);
        Assert.Contains(new Goods(Resource.Gold, 30), loot);
        Assert.Contains(new Goods(Resource.Bread, 50), loot);
        Assert.All(loot, g => Assert.InRange(g.Amount, 1, before[g.Resource] / 2));

        Assert.True(game.TrySettle(campaign, Settlement.Plunder, takesCaptives: false));
        Assert.False(game.TrySettle(campaign, Settlement.Plunder, takesCaptives: false));
        Assert.Null(village.Battle);
        Assert.Equal(reputation + BattleBehavior.PlunderReputation, game.Reputation);
        Assert.Equal(Math.Max(0, mood - 30), village.Mood);
        Assert.Equal(0, village.Relation);
        Assert.Equal(other - 12, game.Neighbors.First(n => n != village).Relation);
        Assert.All(loot, g => Assert.Equal(before[g.Resource] - g.Amount, village.Stock[g.Resource]));
        Assert.All(loot, g => Assert.Equal(cargo[g.Resource] + g.Amount, campaign.Cargo[g.Resource]));
        Assert.Equal(CampaignState.Returning, campaign.State);

        int gold = game.Stock[Resource.Gold];
        Assert.Contains(RunHome(game), n => n is LootBrought brought && brought.Loot.Contains(new Goods(Resource.Gold, 30)));
        Assert.Equal(gold + 30, game.Stock[Resource.Gold]);
    }

    [Fact]
    public void SparedVillageKeepsItsStockAndItsWounded()
    {
        (GameState game, Campaign campaign, Neighbor village) = StartAtCamp();
        game.AttackVillage(campaign);
        Fight(game, village);
        float reputation = game.Reputation;
        int stock = village.Stock.Contents.Sum(g => g.Amount), residents = village.Residents, down = game.Defenders.Count(d => d.State == DefenderState.Down);
        Assert.True(game.TrySettle(campaign, Settlement.Spare, takesCaptives: false));
        Assert.Equal((reputation, stock, residents), (game.Reputation, village.Stock.Contents.Sum(g => g.Amount), village.Residents));
        Assert.True(village.WoundedFighters >= down);
        Assert.Empty(game.Captives);
        Run(game, 100);
        Assert.Empty(game.Defenders);

        // The wounded recover little by little.
        int wounded = village.WoundedFighters;
        Run(game, GameDate.TicksPerDay);
        Assert.Equal(Math.Max(0, wounded - 1), village.WoundedFighters);
    }

    [Fact]
    public void WeakAttackFailsAndTheWoundedAreCaptured()
    {
        (GameState game, Campaign campaign, Neighbor village) = StartAtCamp(60, 8, 7, attackers: 8);
        List<Resident> members = game.GetMembers(campaign).ToList();
        game.AttackVillage(campaign);
        List<News> news = Fight(game, village);
        VillageHeldOut end = Assert.Single(news.OfType<VillageHeldOut>());
        Assert.Null(village.Battle);
        List<Captive> ours = game.Captives.Where(c => c.IsOurs).ToList();
        Assert.True(end.Captured > 0);
        Assert.Equal(end.Captured, ours.Count);
        Assert.All(ours, c =>
        {
            Assert.Contains(c.Person, members);
            Assert.DoesNotContain(c.Person, game.Residents);
            Assert.Contains(c.Person, game.People);
            Assert.Equal((0, 0, null, Weapon.None), (c.Person.SquadId, c.Person.CampaignId, c.Person.EmployerId, c.Person.Weapon));
        });
        int dead = news.OfType<ResidentDied>().Count(d => d.Cause == DeathCause.Battle);
        Assert.Equal(members.Count, dead + ours.Count + members.Count(game.Residents.Contains));
        if (campaign.State == CampaignState.Camping) game.TryEnd(campaign);
        RunHome(game);
        Assert.Empty(game.Defenders);
    }

    [Fact]
    public void WoundedLieInTheVillageUntilTheBattleIsDecided()
    {
        (GameState game, Campaign campaign, Neighbor village) = StartAtCamp();
        game.AttackVillage(campaign);
        while (!game.GetMembers(campaign).Any(m => village.Contains(m.Tile) && m.NextTile is null)) game.Advance();
        Resident member = game.GetMembers(campaign).First(m => village.Contains(m.Tile) && m.NextTile is null);
        member.Health = 40;
        member.IsWounded = true;
        SquadBehavior.Lose(game, member);
        TilePos place = member.Tile;
        Run(game, 10);
        Assert.Equal((place, Activity.Down), (member.Tile, member.Activity));
        Fight(game, village);
        Run(game, 250);
        Assert.InRange(Fighting.Distance(member.Tile, campaign.CampSite), 0, 5);
        Assert.Contains(member, game.Residents);
    }

    [Fact]
    public void RetreatEndsTheAttackAndHoldingBackDoesToo()
    {
        (GameState game, Campaign campaign, Neighbor village) = StartAtCamp();
        game.AttackVillage(campaign);
        foreach (Squad squad in game.Squads) game.Retreat(squad);
        Assert.Contains(new VillageHeldOut(village.Name, 0), Fight(game, village));
        Assert.Equal(CampaignState.Camping, campaign.State);
        Assert.Equal(24, game.GetMembers(campaign).Count());

        // A second attempt is possible but costs reputation again.
        float reputation = game.Reputation;
        Assert.Equal(OrderResult.Ok, game.AttackVillage(campaign));
        Assert.Equal(reputation + BattleBehavior.AttackReputation, game.Reputation);
        Assert.Contains(new VillageDefeated(village.Name), Fight(game, village));
    }

    [Fact]
    public void GoingHomeDuringTheBattleLeavesTheWoundedBehind()
    {
        (GameState game, Campaign campaign, Neighbor village) = StartAtCamp();
        game.AttackVillage(campaign);
        while (!game.GetMembers(campaign).Any(m => village.Contains(m.Tile))) game.Advance();
        Resident member = game.GetMembers(campaign).First(m => village.Contains(m.Tile));
        member.Health = 40;
        member.IsWounded = true;
        SquadBehavior.Lose(game, member);
        Assert.True(game.TryEnd(campaign));
        Assert.Null(village.Battle);
        Assert.Equal(member, Assert.Single(game.Captives).Person);
        Assert.Equal(23, game.GetMembers(campaign).Count());
        RunHome(game);
    }

    [Fact]
    public void CaptivesWalkHomeWithTheCampaignAndMayLeaveAfterTenDays()
    {
        (GameState game, Campaign campaign, Neighbor village) = StartAtCamp(40, 0, 0);
        game.AttackVillage(campaign);
        Fight(game, village);
        int possible = game.CountPossibleCaptives(campaign), residents = village.Residents;
        Assert.True(possible > 0);
        Assert.True(game.TrySettle(campaign, Settlement.Spare, takesCaptives: true));
        Assert.Equal((possible, residents - possible), (game.Captives.Count, village.Residents));
        Assert.All(game.Captives, c => Assert.False(game.TryRelease(c)));
        Assert.All(game.Captives, c => Assert.Equal(0, game.GetChance(c)));

        RunHome(game);
        List<Captive> captives = game.Captives.ToList();
        Assert.Equal(possible, captives.Count);
        Assert.Equal(game.Residents.Count + possible, Provisions.CountPortions(game));
        Assert.All(captives, c => Assert.Equal((0, Captive.MaxDays), (c.CampaignId, game.Date.DaysUntil(c.EndTick))));
        Run(game, 300);
        Assert.All(captives, c => Assert.InRange(Fighting.Distance(c.Person.Tile, game.Map.Start), 0, 12));

        List<News> news = Run(game, Captive.MaxDays * GameDate.TicksPerDay);
        Assert.Equal(possible, news.OfType<CaptiveWentHome>().Count());
        Assert.Empty(game.Captives);
        Assert.All(captives, c => Assert.True(c.Person.Satiety > 20));
    }

    [Fact]
    public void ReleasingACaptiveIsRemembered()
    {
        (GameState game, Captive captive, Neighbor home) = WithCaptive();
        (float reputation, float relation, int residents) = (game.Reputation, home.Relation, home.Residents);
        Assert.True(game.TryRelease(captive));
        Assert.False(game.TryRelease(captive));
        Assert.Equal((reputation + 1, relation + 4, residents + 1), (game.Reputation, home.Relation, home.Residents));
        Assert.Contains(game.Strangers, s => s.Person == captive.Person && s.IsLeaving && !s.IsOpenToTalk);
        Run(game, 3 * GameDate.TicksPerDay);
        Assert.DoesNotContain(captive.Person, game.People);
    }

    [Fact]
    public void VillagePaysRansomIfItCan()
    {
        (GameState game, Captive captive, Neighbor home) = WithCaptive();
        home.Stock[Resource.Gold] = 9;
        Assert.Equal(0, game.GetRansom(captive));
        Assert.False(game.TryRansom(captive));
        home.Stock[Resource.Gold] = 40;
        int gold = game.Stock[Resource.Gold];
        Assert.Equal(20, game.GetRansom(captive));
        Assert.True(game.TryRansom(captive));
        Assert.Equal((gold + 20, 20), (game.Stock[Resource.Gold], home.Stock[Resource.Gold]));
        Assert.Empty(game.Captives);
        home.Stock[Resource.Gold] = 500;
        Assert.False(game.TryRansom(captive));
    }

    [Fact]
    public void PersuadingCaptivesIsHardAndEndsAfterTwoRefusals()
    {
        int accepted = 0;
        for (int i = 0; i < 40; i++)
        {
            (GameState game, Captive captive, _) = i == 0 ? WithCaptive() : Shifted(i);
            int chance = game.GetChance(captive), residents = game.Residents.Count;
            Assert.InRange(chance, 5, 40);
            if (game.TryPersuade(captive))
            {
                accepted++;
                Assert.Contains(captive.Person, game.Residents);
                Assert.Equal((residents + 1, 0), (game.Residents.Count, game.Captives.Count));
                continue;
            }
            Assert.True(game.GetChance(captive) < chance);
            if (game.TryPersuade(captive)) continue;
            Assert.Equal(0, game.GetChance(captive));
            Assert.False(game.TryPersuade(captive));
        }
        Assert.InRange(accepted, 4, 22);

        static (GameState, Captive, Neighbor) Shifted(int rolls)
        {
            (GameState game, Captive captive, Neighbor home) = WithCaptive();
            for (int i = 0; i < rolls; i++) game.Random.Next(100);
            return (game, captive, home);
        }
    }

    [Fact]
    public void HungryCaptivesRunAway()
    {
        (GameState game, Captive captive, Neighbor home) = WithCaptive();
        captive.Person.Satiety = 1;
        foreach (Goods goods in game.Stock.Contents) game.Stock[goods.Resource] = 0;
        Assert.Contains(new CaptiveEscaped(captive.Person.Name, home.Name), Run(game, 20));
        Assert.Empty(game.Captives);
    }

    [Fact]
    public void OurPeopleCanBeBoughtFreeAndWalkHome()
    {
        (GameState game, Resident member, Captive captive, Neighbor village) = WithLostMember();
        Assert.Contains(captive, game.Captives);
        game.Stock[Resource.Gold] = CaptiveBehavior.PriceOfOurs - 1;
        Assert.False(game.TryRansom(captive));
        game.Stock[Resource.Gold] = CaptiveBehavior.PriceOfOurs;
        int gold = village.Stock[Resource.Gold];
        Assert.True(game.TryRansom(captive));
        Assert.Equal((0, gold + CaptiveBehavior.PriceOfOurs), (game.Stock[Resource.Gold], village.Stock[Resource.Gold]));
        Assert.True(member.IsTravelling);
        RunHome(game);
        Assert.Contains(member, game.Residents);
        Assert.InRange(Fighting.Distance(member.Tile, game.Map.Start), 0, 15);
        Assert.True(member.Satiety > 20);
    }

    [Fact]
    public void WithoutRansomTheyStayForGood()
    {
        (GameState game, Resident member, _, Neighbor village) = WithLostMember();
        List<News> news = Run(game, Captive.MaxDays * GameDate.TicksPerDay + 1);
        Assert.Contains(new CaptiveStayed(member.Name, village.Name), news);
        Assert.DoesNotContain(member, game.People);
    }

    [Fact]
    public void VictoryFreesOurPeople()
    {
        (GameState game, Campaign campaign, Neighbor village) = StartAtCamp();
        Resident member = game.GetMembers(campaign).First();
        Capture(game, village, member);
        Assert.Equal(23, game.GetMembers(campaign).Count());
        game.AttackVillage(campaign);
        Assert.Contains(new CaptivesFreed(village.Name, 1), Fight(game, village));
        Assert.Contains(member, game.GetMembers(campaign));
        game.TrySettle(campaign, Settlement.Spare, false);
        RunHome(game);
        Assert.Contains(member, game.Residents);
    }

    [Fact]
    public void HostileVillagesOnlyAcceptGiftsAndForgiveSlowly()
    {
        GameState game = GameState.NewGame(42);
        while (game.Residents.Count < 10) game.AddResident(StartingVillage.CreatePerson(game, game.Leader!.Tile));
        game.Stock[Resource.Bread] = 1000;
        game.Stock[Resource.Wood] = 1000;
        Neighbor village = game.Neighbors.MinBy(n => game.GetTravelDays(n))!;
        var place = Enumerable.Range(4, 20).Select(x => new TilePos(game.Map.Start.X + x, game.Map.Start.Y + 6)).First(t => game.CheckPlacement(StructureKind.TradingPost, t) == PlacementResult.Ok);
        game.TryBuild(StructureKind.TradingPost, place);
        Structure post = game.Map.Structures.Single(s => s.Kind == StructureKind.TradingPost);
        post.WorkDone = post.Info.BuildWork;
        var plan = new CaravanPlan(village.Id, 1, [new Goods(Resource.Wood, 10)], []);
        Assert.Equal(CaravanProblem.None, game.CheckCaravan(post, plan));
        village.Relation = 10;
        Assert.Equal(CaravanProblem.Hostile, game.CheckCaravan(post, plan));
        Assert.Equal(CaravanProblem.None, game.CheckCaravan(post, plan with { IsGift = true }));
        Run(game, 20 * GameDate.TicksPerDay);
        Assert.Equal(15, village.Relation, 0.3f);
        Assert.False(village.IsHostile);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void SavedBattleContinuesTheSame(int stage)
    {
        (GameState game, Campaign campaign, Neighbor village) = StartAtCamp(attackers: stage == 3 ? 8 : 24);
        game.AttackVillage(campaign);
        if (stage == 0) Run(game, 60);
        else Fight(game, village);
        if (stage == 2) game.TrySettle(campaign, Settlement.Plunder, true);
        game.TakeNews();
        GameState loaded = SaveSerializer.Deserialize(SaveSerializer.Serialize(game));
        Assert.Equal(game.Defenders.Count, loaded.Defenders.Count);
        Assert.Equal(game.Captives.Count, loaded.Captives.Count);
        for (int i = 0; i < 400; i++)
        {
            game.Advance();
            loaded.Advance();
        }
        Assert.Equal(SaveSerializer.Serialize(game), SaveSerializer.Serialize(loaded));
    }

    [Fact]
    public void OldSavesKnowNoBattles()
    {
        JsonNode save = JsonNode.Parse(CampSave.Value)!;
        JsonObject village = save["Village"]!.AsObject();
        save["Version"] = 17;
        village.Remove("Defenders");
        village.Remove("Captives");
        village["Campaigns"]![0]!.AsObject().Remove("Cargo");
        foreach (JsonNode? neighbor in village["Neighbors"]!.AsArray())
        {
            neighbor!.AsObject().Remove("Battle");
            neighbor.AsObject().Remove("WoundedFighters");
        }
        GameState old = SaveSerializer.Deserialize(save.ToJsonString());
        Assert.Empty(old.Defenders);
        Assert.Empty(old.Captives);
        Assert.Equal(CampaignState.Camping, Assert.Single(old.Campaigns).State);
        Assert.All(old.Neighbors, n => Assert.Null(n.Battle));
    }

    [Fact]
    public void RejectsInvalidBattles()
    {
        (GameState game, Campaign campaign, _) = StartAtCamp();
        game.AttackVillage(campaign);
        game.AddCaptive(new Captive { Person = StartingVillage.CreatePerson(game, game.Leader!.Tile), NeighborId = 1 });
        string saved = SaveSerializer.Serialize(game);
        SaveSerializer.Deserialize(saved);
        void Rejects(Action<JsonNode> change)
        {
            JsonNode save = JsonNode.Parse(saved)!;
            change(save["Village"]!);
            Assert.Throws<SaveFormatException>(() => SaveSerializer.Deserialize(save.ToJsonString()));
        }
        Rejects(v => v["Defenders"] = null);
        Rejects(v => v["Defenders"]![0]!["NeighborId"] = 999);
        Rejects(v => v["Defenders"]![0]!["Health"] = 0);
        Rejects(v => v["Defenders"]![0]!["State"] = 7);
        Rejects(v => v["Defenders"]![0]!["PostX"] = -1);
        Rejects(v => v["Defenders"]![0]!["Id"] = v["Defenders"]![1]!["Id"]!.GetValue<int>());
        Rejects(v => v["Neighbors"]!.AsArray().First(n => n!["Battle"] is not null)!["Battle"] = null);
        Rejects(v => v["Neighbors"]!.AsArray().First(n => n!["Battle"] is not null)!["Battle"]!["Defenders"] = -1);
        Rejects(v => v["Captives"] = null);
        Rejects(v => v["Captives"]![0]!["NeighborId"] = 999);
        Rejects(v => v["Captives"]![0]!["CampaignId"] = 99);
        Rejects(v => v["Captives"]![0]!["Person"]!["IsLeader"] = true);
        Rejects(v => v["Captives"]![0]!["Person"]!["Id"] = 1);
    }

    private static void Capture(GameState game, Neighbor village, Resident member)
    {
        member.Tile = village.Square.First(game.Map.IsWalkable);
        member.Halt();
        member.Health = 40;
        member.IsWounded = true;
        SquadBehavior.Lose(game, member);
        CaptiveBehavior.Lose(game, village, member);
    }

    private static (GameState Game, Resident Member, Captive Captive, Neighbor Village) WithLostMember()
    {
        GameState game = GameState.NewGame(42);
        game.Stock[Resource.Bread] = 1000;
        Neighbor village = game.Neighbors.MinBy(n => game.GetTravelDays(n))!;
        Resident member = game.Residents[1];
        Capture(game, village, member);
        return (game, member, game.Captives[0], village);
    }
}
