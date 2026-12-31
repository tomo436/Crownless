using System.Text.Json.Nodes;
using Crownless.Simulation.Combat;
using Crownless.Simulation.Economy;
using Crownless.Simulation.Neighbors;
using Crownless.Simulation.People;
using Crownless.Simulation.Realms;
using Crownless.Simulation.Saving;
using Crownless.Simulation.Time;
using Xunit;
using static Crownless.Simulation.Tests.KingdomTests;

namespace Crownless.Simulation.Tests;

/// <summary>Alliances: negotiating, help in both directions, breaking and the pact of the kingdoms.</summary>
public class AllianceTests
{
    /// <summary>One kingdom, and the nearest free village.</summary>
    private static (GameState Game, Kingdom Kingdom, Neighbor Village) StartFree(bool isAllied = false)
    {
        (GameState game, Kingdom kingdom, _, _) = KingdomTests.Start(residents: 12);
        game.TruceTick = 0;
        Neighbor village = game.Neighbors.Where(n => game.KingdomOf(n) is null).OrderBy(n => (game.GetTravelDays(n), n.Id)).First();
        if (isAllied) AllianceBehavior.Make(game, village);
        game.TakeNews();
        return (game, kingdom, village);
    }

    private static Kingdom AddKingdom(GameState game, Neighbor capital)
    {
        var second = new Kingdom { CapitalId = capital.Id, Color = 1 };
        game.AddKingdom(second);
        KingdomBehavior.Bind(second, game.Neighbors.First(n => game.KingdomOf(n) is null));
        return second;
    }

    private static void Visit(GameState game, Neighbor village) => game.Leader!.Tile = village.Square.First(game.Map.IsWalkable);

    /// <summary>Two militia fighters stand in the village without having walked there.</summary>
    private static Campaign Station(GameState game, Neighbor village)
    {
        Assert.NotEqual(0, game.CallMilitia());
        Squad squad = game.Squads.First(s => !s.IsLevy);
        Assert.Equal(CampaignProblem.None, game.SendCampaign(village, [squad.Id]));
        Campaign campaign = game.Campaigns[^1];
        campaign.State = CampaignState.Camping;
        foreach (Resident member in game.GetMembers(campaign)) member.Tile = campaign.CampSite;
        return campaign;
    }

    private static Messenger Receive(GameState game)
    {
        RunUntil(game, () => game.Messenger is { IsWaiting: true }, 3);
        return game.Messenger!;
    }

    private static void AskForHelp(GameState game, Neighbor ally, int strength = 1)
    {
        Assert.True(PleaBehavior.TryAnnounceRaid(game, ally, strength));
        Receive(game);
    }

    [Fact]
    public void FriendshipTradeAndACommonEnemyHelp()
    {
        (GameState game, Kingdom kingdom, Neighbor village) = StartFree();
        AllianceInterest before = game.GetInterest(village);
        Assert.Equal((0, 15, 0), (before.Relation, before.Enemy, before.Trade));
        village.Relation = 80;
        NeighborBehavior.Remember(game, village);
        AllianceInterest after = game.GetInterest(village);
        Assert.Equal((24, 15, 10), (after.Relation, after.Enemy, after.Trade));
        Assert.Equal(before.Chance + 34, after.Chance);
        KingdomBehavior.Dissolve(game, kingdom);
        Assert.Equal(0, game.GetInterest(village).Enemy);
    }

    [Fact]
    public void TheLeaderNegotiatesAtTheVillageFire()
    {
        (GameState game, _, Neighbor village) = StartFree();
        village.Relation = 100;
        Assert.Equal(AllianceProblem.LeaderAway, game.CheckAlliance(village));
        Assert.False(game.TryAlly(village));
        Visit(game, village);
        Assert.Equal(AllianceProblem.None, game.CheckAlliance(village));
        for (int i = 0; i < 50 && !game.TryAlly(village); i++)
        {
            Assert.Equal(AllianceProblem.TooSoon, game.CheckAlliance(village));
            village.NextTalkTick = 0;
            village.Relation = 100;
        }
        Assert.Same(village, Assert.Single(game.Allies));
        Assert.Contains(new AllianceMade(village.Name), game.TakeNews());
        Assert.Equal(AllianceProblem.AlreadyAllied, game.CheckAlliance(village));
    }

    [Fact]
    public void SomeVillagesCannotBecomeAllies()
    {
        (GameState game, Kingdom kingdom, Neighbor village) = StartFree();
        Neighbor capital = game.FindNeighbor(kingdom.CapitalId)!;
        Assert.Equal(AllianceProblem.HasLord, game.CheckAlliance(game.VassalsOf(kingdom).First()));
        village.Relation = 0;
        Assert.Equal(AllianceProblem.Hopeless, game.CheckAlliance(village));
        kingdom.IsAngry = true;
        Assert.Equal(AllianceProblem.Quarrel, game.CheckAlliance(capital));
        kingdom.IsAngry = false;
        AllianceBehavior.Make(game, capital);
        AddKingdom(game, village);
        Assert.Equal(AllianceProblem.OtherKingdom, game.CheckAlliance(village));
        LordBehavior.Submit(game, game.Kingdoms[1]);
        Assert.Equal(AllianceProblem.YouHaveLord, game.CheckAlliance(village));
        Assert.Empty(game.Allies);
    }

    [Fact]
    public void AnAlliedKingdomLeavesYouAlone()
    {
        (GameState game, Kingdom kingdom, _) = StartFree();
        AllianceBehavior.Make(game, game.FindNeighbor(kingdom.CapitalId)!);
        game.Stock[Resource.Wood] = 1000;
        kingdom.NextConquestTick = long.MaxValue;
        kingdom.NextWarTick = long.MaxValue;
        game.NextFoundingTick = long.MaxValue;
        for (int i = 0; i < 300; i++) KingdomBehavior.StartDay(game);
        Assert.Null(game.Envoy);
        Assert.Null(kingdom.March);
    }

    [Fact]
    public void AlliesHelpAgainstAnArmyAndGoHomeAfterwards()
    {
        (GameState game, Kingdom kingdom, Neighbor ally) = StartFree(isAllied: true);
        ally.Stock[Resource.Swords] = 1;
        InvasionBehavior.Prepare(game, kingdom, 6);
        Assert.False(AllianceBehavior.IsHelping(game, ally));
        List<News> news = RunUntil(game, () => game.Invasion!.State == InvasionState.Marching, 5);

        List<Resident> helpers = game.GetLevies(ally).ToList();
        Assert.Contains(new AlliesArrived(ally.Name, helpers.Count), news);
        Assert.InRange(helpers.Count, 2, 6);
        Assert.Single(helpers, h => h.Weapon == Weapon.Sword);
        int before = ally.Residents;
        Assert.InRange(ally.Alliance!.Trust, 45, 48);
        Squad squad = game.FindSquad(helpers[0].SquadId)!;
        Assert.True(game.IsGuest(squad));
        Assert.Equal(OrderResult.Ok, game.Hold(squad));
        Assert.Equal(CampaignProblem.SquadBusy, game.CheckCampaign(ally, [squad.Id]));

        game.Invasion = null;
        RunUntil(game, () => !game.GetLevies(ally).Any(), 1);
        Assert.Equal(before + helpers.Count, ally.Residents);
        Assert.Equal(1, ally.Stock[Resource.Swords]);
    }

    [Fact]
    public void AnAllyWithoutTrustStaysAtHome()
    {
        (GameState game, _, Neighbor ally) = StartFree(isAllied: true);
        ally.Alliance!.Trust = 20;
        AllianceBehavior.SendHelp(game, 6);
        Assert.Empty(game.GetLevies(ally));
    }

    [Fact]
    public void AMessengerAsksForHelp()
    {
        (GameState game, _, Neighbor ally) = StartFree(isAllied: true);
        Assert.True(PleaBehavior.TryAnnounceRaid(game, ally, 9));
        List<News> news = RunUntil(game, () => game.Messenger is { IsWaiting: true }, 3);
        HelpRequested request = Assert.Single(news.OfType<HelpRequested>());
        Assert.Equal(ally.Name, request.Village);
        // Enough time to send a squad there.
        Assert.True(request.Days > game.GetTravelDays(ally) + 1);
        Assert.False(PleaBehavior.TryAnnounceRaid(game, ally, 9));
        Assert.True(game.TryAnswerMessenger(isYes: true));
        Assert.Equal(PleaState.Promised, game.Plea!.State);
        Assert.False(game.TryAnswerMessenger(isYes: true));
        RunUntil(game, () => game.Messenger is null, 4);
    }

    [Fact]
    public void WhoeverKeepsTheirWordGainsTrust()
    {
        (GameState game, _, Neighbor ally) = StartFree(isAllied: true);
        AskForHelp(game, ally);
        game.TryAnswerMessenger(isYes: true);
        Campaign campaign = Station(game, ally);
        Assert.True(game.IsGarrison(campaign));
        float reputation = game.Reputation, relation = ally.Relation;
        List<News> news = RunUntil(game, () => game.Plea is null, 8);
        Assert.Contains(new AllyHelped(ally.Name), news);
        Assert.Contains(news, n => n is NeighborRaided { HadHelp: true, WasRepelled: true });
        Assert.InRange(ally.Alliance!.Trust, 75, 78);
        Assert.Equal(relation + 8, ally.Relation, 0.5f);
        Assert.True(game.Reputation >= reputation + 3);
        Assert.Equal(CampaignState.Returning, campaign.State);
    }

    [Fact]
    public void ABrokenPromiseIsWorseThanARefusal()
    {
        (GameState refused, _, Neighbor first) = StartFree(isAllied: true);
        AskForHelp(refused, first);
        refused.TryAnswerMessenger(isYes: false);
        Assert.InRange(first.Alliance!.Trust, 25, 26);
        RunUntil(refused, () => refused.Plea is null, 8);
        Assert.NotNull(first.Alliance);

        (GameState broken, _, Neighbor second) = StartFree(isAllied: true);
        AskForHelp(broken, second);
        broken.TryAnswerMessenger(isYes: true);
        List<News> news = RunUntil(broken, () => broken.Plea is null, 8);
        Assert.Contains(new AllyLetDown(second.Name, WasLate: false), news);
        Assert.True(broken.Reputation < refused.Reputation);
        // That is the end of the alliance.
        AllianceBehavior.StartDay(broken);
        Assert.Null(second.Alliance);
        Assert.Contains(new AllianceEnded(second.Name, AllianceEnd.Distrust), news.Concat(broken.TakeNews()));
    }

    [Fact]
    public void IgnoringTheMessengerIsARefusal()
    {
        (GameState game, _, Neighbor ally) = StartFree(isAllied: true);
        AskForHelp(game, ally);
        List<News> news = RunUntil(game, () => game.Plea!.State == PleaState.Refused, 3);
        Assert.Contains(new HelpRefused(ally.Name), news);
    }

    [Fact]
    public void SquadsOnTheWayAreForgiven()
    {
        (GameState game, _, Neighbor ally) = StartFree(isAllied: true);
        AskForHelp(game, ally);
        game.TryAnswerMessenger(isYes: true);
        Station(game, ally).State = CampaignState.Outbound;
        PleaBehavior.AfterBattle(game, ally, attacker: null);
        Assert.InRange(ally.Alliance!.Trust, 40, 41);
        Assert.Contains(new AllyLetDown(ally.Name, WasLate: true), game.TakeNews());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AKingdomMarchesAgainstYourAlly(bool isWon)
    {
        (GameState game, Kingdom kingdom, Neighbor ally) = StartFree(isAllied: true);
        Neighbor capital = game.FindNeighbor(kingdom.CapitalId)!;
        // The others are too strong.
        foreach (Neighbor other in game.Neighbors.Where(n => n != ally && game.KingdomOf(n) is null)) other.Residents = 400;
        ally.WoundedFighters = 100;
        game.NextFoundingTick = long.MaxValue;
        for (int i = 0; i < 1000 && kingdom.March is null; i++) KingdomBehavior.StartDay(game);
        Assert.Equal(ally.Id, kingdom.March!.VillageId);
        Assert.Equal(kingdom.CapitalId, game.Plea!.KingdomId);
        float relation = capital.Relation;
        if (isWon) Station(game, ally);
        ally.WoundedFighters = isWon ? -100 : 100;
        List<News> news = RunUntil(game, () => game.Plea is null, 12);
        if (isWon)
        {
            Assert.Contains(new AllyDefended(capital.Name, ally.Name, HadHelp: true), news);
            Assert.NotNull(ally.Alliance);
            Assert.True(capital.Relation < relation - 5);
        }
        else
        {
            Assert.Contains(new AllianceEnded(ally.Name, AllianceEnd.Conquered), news);
            Assert.Same(kingdom, game.KingdomOf(ally));
            Assert.Null(ally.Alliance);
        }
    }

    [Fact]
    public void IfTheArmyTurnsBackThePromiseCounts()
    {
        (GameState game, Kingdom kingdom, Neighbor ally) = StartFree(isAllied: true);
        Assert.True(MarchBehavior.TryStart(game, kingdom, ally, isWar: false));
        Receive(game);
        game.TryAnswerMessenger(isYes: true);
        MarchBehavior.End(game, kingdom);
        game.Advance();
        Assert.Null(game.Plea);
        Assert.InRange(ally.Alliance!.Trust, 55, 56);
        Assert.Contains(new DangerPassed(ally.Name), game.TakeNews());
    }

    [Fact]
    public void BreakingAnAllianceCostsYourGoodName()
    {
        (GameState game, Kingdom kingdom, Neighbor ally) = StartFree(isAllied: true);
        Neighbor other = game.Neighbors.First(n => n != ally && game.KingdomOf(n) is null);
        AllianceBehavior.Make(game, other);
        float reputation = game.Reputation;
        Campaign campaign = Station(game, ally);
        Assert.Equal(OrderResult.Ally, game.AttackVillage(campaign));
        Assert.True(game.TryBreakAlliance(ally));
        Assert.False(game.TryBreakAlliance(ally));
        Assert.Equal(reputation + GameState.BrokenAllianceReputation, game.Reputation);
        Assert.Equal(25, ally.Relation);
        Assert.Equal(40, other.Alliance!.Trust);
        Assert.Equal(OrderResult.Ok, game.AttackVillage(campaign));
        Assert.False(kingdom.IsAngry);
    }

    [Fact]
    public void AttackingAVassalOfAnAlliedKingdomBreaksTheAlliance()
    {
        (GameState game, Kingdom kingdom, _) = StartFree();
        Neighbor capital = game.FindNeighbor(kingdom.CapitalId)!;
        AllianceBehavior.Make(game, capital);
        KingdomBehavior.Provoke(game, game.VassalsOf(kingdom).First());
        Assert.Null(capital.Alliance);
        Assert.True(kingdom.IsAngry);
    }

    [Fact]
    public void AnAllyCanStillBecomeYourVassal()
    {
        (GameState game, _, Neighbor ally) = StartFree(isAllied: true);
        RealmBehavior.Subjugate(game, ally);
        Assert.Null(ally.Alliance);
        Assert.NotNull(ally.Vassalage);
    }

    [Fact]
    public void FriendsOfferAnAlliance()
    {
        (GameState game, _, Neighbor village) = StartFree();
        village.Relation = 90;
        for (int i = 0; i < 2000 && game.Messenger is null; i++) AllianceBehavior.StartDay(game);
        Assert.Equal((village.Id, true), (game.Messenger!.VillageId, game.Messenger.IsOffer));
        Receive(game);
        Assert.True(game.TryAnswerMessenger(isYes: true));
        Assert.NotNull(village.Alliance);
    }

    [Fact]
    public void TheWeakerKingdomLooksForHelp()
    {
        (GameState game, Kingdom first, Neighbor village) = StartFree();
        Kingdom second = AddKingdom(game, village);
        foreach (Neighbor n in game.VassalsOf(second).Append(village)) n.WoundedFighters = 100;
        for (int i = 0; i < 2000 && game.Messenger is null; i++) AllianceBehavior.StartDay(game);
        Assert.Equal(village.Id, game.Messenger!.VillageId);
        Receive(game);
        Assert.True(game.TryAnswerMessenger(isYes: false));
        Assert.Null(village.Alliance);
        Assert.True(village.NextTalkTick > game.Date.Tick);
        Assert.NotSame(first, second);
    }

    [Fact]
    public void TheKingdomsStandTogetherAgainstAStrongerRealm()
    {
        (GameState game, Kingdom first, Neighbor village) = StartFree();
        Kingdom second = AddKingdom(game, village);
        int alone = InvasionBehavior.GetArmySize(game, first);
        while (game.Residents.Count < 200) game.AddResident(StartingVillage.CreatePerson(game, game.Leader!.Tile));
        for (int i = 0; i < 300; i++) AllianceBehavior.StartDay(game);
        // Without a realm nobody feels threatened.
        Assert.False(game.HasPact);
        RealmBehavior.Subjugate(game, game.Neighbors.First(n => game.KingdomOf(n) is null && n.Vassalage is null));
        for (int i = 0; i < 300 && !game.HasPact; i++) AllianceBehavior.StartDay(game);
        Assert.True(game.HasPact);
        Assert.Contains(game.TakeNews(), n => n is KingdomsAllied);
        Assert.True(InvasionBehavior.GetArmySize(game, first) > alone);

        for (int i = 0; i < 300; i++) WarBehavior.StartDay(game);
        Assert.Empty(game.Wars);
        KingdomBehavior.Provoke(game, village);
        Assert.True(first.IsAngry && second.IsAngry);

        AllianceBehavior.Make(game, village);
        Assert.False(game.HasPact);
        Assert.Contains(game.TakeNews(), n => n is KingdomsParted);
    }

    [Fact]
    public void EverythingIsSaved()
    {
        (GameState game, _, Neighbor ally) = StartFree(isAllied: true);
        AskForHelp(game, ally, 7);
        game = SaveSerializer.Deserialize(SaveSerializer.Serialize(game));
        Assert.Equal((ally.Id, 7, PleaState.Asked), (game.Plea!.VillageId, game.Plea.Strength, game.Plea.State));
        Assert.True(game.TryAnswerMessenger(isYes: true));
        string saved = SaveSerializer.Serialize(game);
        Assert.Equal(saved, SaveSerializer.Serialize(SaveSerializer.Deserialize(saved)));
    }

    [Fact]
    public void OlderSaveGamesHaveNoAlliances()
    {
        (GameState game, _, _) = StartFree();
        JsonNode save = JsonNode.Parse(SaveSerializer.Serialize(game))!;
        save["Version"] = 25;
        foreach (string name in new[] { "Plea", "Messenger", "HasPact" }) save["Village"]!.AsObject().Remove(name);
        foreach (JsonNode? neighbor in save["Village"]!["Neighbors"]!.AsArray()) neighbor!.AsObject().Remove("AllianceTrust");
        game = SaveSerializer.Deserialize(save.ToJsonString());
        Assert.Empty(game.Allies);
        Assert.False(game.HasPact);
    }
}
