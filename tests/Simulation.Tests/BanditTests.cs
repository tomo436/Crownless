using Crownless.Simulation.Combat;
using Crownless.Simulation.Economy;
using Crownless.Simulation.People;
using Crownless.Simulation.Recruiting;
using Crownless.Simulation.Saving;
using Crownless.Simulation.Time;
using Crownless.Simulation.World;
using System.Text.Json.Nodes;
using Xunit;

namespace Crownless.Simulation.Tests;

public class BanditTests
{
    [Fact]
    public void BanditsComeOnlyFromTheSecondYear()
    {
        GameState game = CreateRichVillage(8);
        while (game.Date.Year == 1)
        {
            Assert.Null(game.Camp);
            AdvanceSafely(game);
        }
        for (int i = 0; i < 40 * GameDate.TicksPerDay && game.Camp is null; i++) AdvanceSafely(game);
        BanditCamp camp = Assert.IsType<BanditCamp>(game.Camp);
        Assert.True(camp.DistanceTo(game.Map.Start) > 25);
        Assert.InRange(game.Bandits.Count, 2, 12);
        Assert.Contains(game.TakeNews(), n => n is CampPitched);
        Assert.True(camp.NextRaidTick > game.Date.Tick + 2 * GameDate.TicksPerDay);
    }

    [Fact]
    public void PaidTributePreventsTheRaid()
    {
        (GameState game, BanditCamp camp) = CreateCamp(8);
        Assert.False(game.TryPayBandits());
        AdvanceToDemand(game);
        Assert.True(camp.IsDemanding);
        Assert.Contains(game.TakeNews(), n => n is TributeDemanded);
        long raid = camp.NextRaidTick;
        int bread = game.Stock[Resource.Bread], demanded = camp.Demand.Single(g => g.Resource == Resource.Bread).Amount;
        float reputation = game.Reputation;

        Assert.True(game.CanPayBandits);
        Assert.True(game.TryPayBandits());
        Assert.Equal((bread - demanded, demanded), (game.Stock[Resource.Bread], camp.Loot[Resource.Bread]));
        Assert.True(!camp.IsDemanding && camp.NextRaidTick > raid && game.Reputation < reputation);
        while (game.Date.Tick <= raid + 100) AdvanceSafely(game);
        Assert.False(camp.IsRaiding);
        Assert.DoesNotContain(game.TakeNews(), n => n is RaidStarted);
    }

    [Fact]
    public void EveryPaymentRaisesTheNextDemand()
    {
        (GameState game, BanditCamp camp) = CreateCamp(8);
        var shares = new List<float>();
        for (int i = 0; i < 3; i++)
        {
            AdvanceToDemand(game);
            shares.Add(camp.Demand.Single(g => g.Resource == Resource.Bread).Amount / (float)game.Stock[Resource.Bread]);
            Assert.True(game.TryPayBandits());
        }
        Assert.True(shares[0] < shares[1] && shares[1] < shares[2], string.Join(" ", shares));
    }

    [Fact]
    public void TributeNeedsEverythingInStock()
    {
        (GameState game, BanditCamp camp) = CreateCamp(8);
        AdvanceToDemand(game);
        game.Stock[Resource.Wood] = 0;
        Assert.False(game.CanPayBandits || game.TryPayBandits());
        Assert.True(camp.IsDemanding);
    }

    [Fact]
    public void UndefendedVillageIsPlunderedButNobodyIsKilled()
    {
        (GameState game, BanditCamp camp) = CreateCamp(8, onlyMeek: true);
        int before = game.Stock.Contents.Sum(g => g.Amount);
        RaidEnded end = RunRaid(game, camp);
        Assert.NotEmpty(end.Lost);
        Assert.True(game.Stock.Contents.Sum(g => g.Amount) < before);
        Assert.Equal(0, game.Chronicle.Deaths);
        // Only the leader confronts a single robber and may get hurt.
        Assert.All(game.Residents.Where(r => !r.IsLeader), r => Assert.False(r.IsWounded));

        for (int i = 0; i < 1500; i++) AdvanceSafely(game);
        Assert.All(end.Lost, g => Assert.True(camp.Loot[g.Resource] >= g.Amount));
        Assert.All(game.Bandits, b => Assert.Equal(BanditState.Guarding, b.State));
    }

    [Fact]
    public void MilitiaDrivesRaidersAway()
    {
        (GameState game, BanditCamp camp) = CreateCamp(14);
        camp.NextRaidTick = game.Date.Tick + 1;
        AdvanceSafely(game);
        Assert.True(camp.IsRaiding);
        game.CallMilitia();
        RaidEnded end = RunRaid(game, camp);
        Assert.Empty(end.Lost);
        Assert.All(game.Bandits, b => Assert.NotEqual(BanditState.Raiding, b.State));
    }

    [Fact]
    public void KilledRaiderDropsHisLoot()
    {
        (GameState game, _) = CreateCamp(8);
        Bandit thief = game.Bandits[0];
        thief.State = BanditState.Returning;
        thief.Carrying = new Goods(Resource.Swords, 3);
        thief.Health = 1;
        thief.Health = 0;
        BanditBehavior.TakeHit(game, game.Leader!, thief);
        Assert.Equal(3, game.Stock[Resource.Swords]);
        Assert.DoesNotContain(thief, game.Bandits);
        Assert.Equal(game.Leader!.Name, Assert.Single(game.TakeNews().OfType<BanditKilled>()).Killer);
    }

    [Fact]
    public void SquadsDestroyTheCampAndTakeTheLoot()
    {
        (GameState game, BanditCamp camp) = CreateCamp(18);
        camp.Loot.Add(new Goods(Resource.Tools, 7));
        camp.NextRaidTick = long.MaxValue / 2;
        game.CallMilitia();
        foreach (Squad squad in game.Squads) Assert.Equal(OrderResult.Ok, game.AttackCamp(squad));
        for (int i = 1; i < 6000 && game.Camp is not null; i++)
        {
            AdvanceSafely(game);
            // With some bad luck a squad loses heart. It then attacks once more after recovering.
            if (i % 200 != 0) continue;
            foreach (Squad squad in game.Squads.Where(s => !s.IsRouted && s.Order != SquadOrder.Attack).ToList()) game.AttackCamp(squad);
        }
        Assert.Null(game.Camp);
        CampDestroyed news = Assert.Single(game.TakeNews().OfType<CampDestroyed>());
        Assert.Contains(new Goods(Resource.Tools, 7), news.Loot);
        Assert.Equal((7, 2), (game.Stock[Resource.Tools], game.Stock[Resource.Swords]));
        for (int i = 0; i < 1500; i++) AdvanceSafely(game);
        Assert.Empty(game.Bandits);
        Assert.True(game.NextCampTick > game.Date.Tick);
    }

    [Fact]
    public void SquadGathersBeforeItAttacksTheCamp()
    {
        (GameState game, BanditCamp camp) = CreateCamp(9);
        camp.NextRaidTick = long.MaxValue / 2;
        game.CallMilitia();
        Squad squad = Assert.Single(game.Squads);
        game.AttackCamp(squad);
        for (int i = 0; i < 2000; i++)
        {
            AdvanceSafely(game);
            if (game.Bandits.All(b => b.TargetId == 0)) continue;
            // Almost the whole squad is there at first contact.
            int near = game.GetMembers(squad).Count(m => camp.DistanceTo(m.Tile) <= 20);
            Assert.True(near >= game.GetMembers(squad).Count() - 1, $"Only {near} are there.");
            return;
        }
        Assert.Fail("The squad never arrives.");
    }

    [Fact]
    public void SoldiersDefendTheStorageFromTheirBarracks()
    {
        (GameState game, BanditCamp camp) = CreateCamp(12, onlyMeek: true);
        game.Stock[Resource.Stone] = 50;
        Structure barracks = Player.BuildFinished(game, StructureKind.Barracks);
        game.Stock[Resource.Swords] = 4;
        for (int i = 0; i < 4; i++) game.Recruit(barracks, SoldierKind.Swordsman);
        foreach (Resident soldier in game.GetSoldiers(barracks)) soldier.Training = Barracks.TrainingTicks;
        while (game.Bandits.Count > 3) game.RemoveBandit(game.Bandits[^1]);
        Assert.Empty(RunRaid(game, camp).Lost);
    }

    [Fact]
    public void SomeBeatenRaidersGiveUp()
    {
        (GameState game, BanditCamp camp) = CreateCamp(6);
        camp.NextRaidTick = long.MaxValue / 2;
        const int count = 40;
        while (game.Bandits.Count < count) game.AddBandit(new Bandit { Id = game.NextAnimalId++, Tile = camp.Door });
        foreach (Bandit bandit in game.Bandits)
        {
            bandit.Halt();
            bandit.State = BanditState.Fleeing;
        }
        for (int i = 0; i < 100; i++) game.Advance();
        Assert.InRange(game.Bandits.Count, count / 4, count * 3 / 4);
        Assert.All(game.Bandits, b => Assert.Equal(BanditState.Guarding, b.State));
    }

    [Fact]
    public void RaidsGrowWithResidentsSuppliesAndYears()
    {
        int small = BanditBehavior.GetRaidSize(CreateRichVillage(4)), large = BanditBehavior.GetRaidSize(CreateRichVillage(40));
        GameState rich = CreateRichVillage(4);
        rich.Stock[Resource.Wood] = 1000;
        Assert.True(small < large && small < BanditBehavior.GetRaidSize(rich));
        Assert.InRange(large, 10, 20);
    }

    [Fact]
    public void AbandonedCampDisappears()
    {
        (GameState game, _) = CreateCamp(6);
        foreach (Bandit bandit in game.Bandits.ToList()) game.RemoveBandit(bandit);
        for (int i = 0; i < 11 * GameDate.TicksPerDay; i++)
        {
            game.Advance();
            if (game.Date.Tick % GameDate.TicksPerDay == 0) BanditBehavior.StartDayAtCamp(game);
        }
        Assert.Null(game.Camp);
    }

    [Fact]
    public void GoodReputationLetsBanditsJoin()
    {
        (GameState game, BanditCamp camp) = CreateCamp(6);
        game.Reputation = 100;
        Assert.Equal(0, game.BanditRecruitChance);
        AdvanceToDemand(game);
        game.Reputation = 50;
        Assert.Equal(0, game.BanditRecruitChance);
        game.Reputation = 100;
        Assert.InRange(game.BanditRecruitChance, 50, 90);

        int joined = 0, refused = 0;
        string saved = SaveSerializer.Serialize(game);
        for (ulong seed = 1; seed <= 20; seed++)
        {
            GameState copy = SaveSerializer.Deserialize(saved);
            for (ulong skip = 0; skip < seed; skip++) copy.Random.Next(100);
            int residents = copy.Residents.Count;
            if (copy.TryRecruitBandits())
            {
                joined++;
                Assert.Null(copy.Camp);
                Assert.Equal(residents + 2, copy.Residents.Count);
                Assert.All(copy.Bandits, b => Assert.True(b.IsLeaving));
            }
            else
            {
                refused++;
                Assert.Equal((0, true), (copy.BanditRecruitChance, copy.Camp!.NextRaidTick <= copy.Date.Tick + GameDate.TicksPerDay));
            }
        }
        Assert.True(joined > 0 && refused > 0 && camp.IsDemanding, $"{joined} to {refused}");
    }

    [Fact]
    public void NoRaidsInWinter()
    {
        GameState game = CreateRichVillage(6);
        while (game.Date.Season != Season.Winter) AdvanceSafely(game);
        BanditBehavior.PitchCamp(game);
        Assert.NotEqual(Season.Winter, new GameDate(game.Camp!.NextRaidTick).Season);
    }

    [Fact]
    public void NobodyBuildsInTheCamp()
    {
        (GameState game, BanditCamp camp) = CreateCamp(6);
        game.Stock[Resource.Wood] = 100;
        Assert.Equal(PlacementResult.Blocked, game.CheckPlacement(StructureKind.Hut, camp.Position));
    }

    [Fact]
    public void ProtectionNeedsSoldiersAndIsWishedForLater()
    {
        Assert.Equal((1, 1, 2), (Wishes.SoldiersNeeded(4), Wishes.SoldiersNeeded(10), Wishes.SoldiersNeeded(11)));
        GameState game = CreateRichVillage(6);
        Assert.False(Wishes.IsMet(game, Wish.Protection, 6));
        game.Residents[2].Soldier = SoldierKind.Archer;
        game.Residents[2].Training = Barracks.TrainingTicks;
        Assert.True(Wishes.IsMet(game, Wish.Protection, 6));

        var early = new List<Wish>();
        var late = new List<Wish>();
        GameState village = CreateRichVillage(6);
        var seen = new HashSet<int>();
        while (village.Date.Year <= 4)
        {
            AdvanceSafely(village);
            foreach (Stranger stranger in village.Strangers.Where(s => s.IsOpenToTalk && seen.Add(s.Id))) (village.Date.Year == 1 ? early : late).Add(stranger.Wish);
        }
        Assert.DoesNotContain(Wish.Protection, early);
        Assert.Contains(Wish.Protection, late);
    }

    [Fact]
    public void RaidSurvivesSaving()
    {
        (GameState game, BanditCamp camp) = CreateCamp(12);
        camp.NextRaidTick = game.Date.Tick + 1;
        for (int i = 0; i < 400; i++) AdvanceSafely(game);
        game.CallMilitia();
        for (int i = 0; i < 50; i++) AdvanceSafely(game);
        string saved = SaveSerializer.Serialize(game);
        GameState loaded = SaveSerializer.Deserialize(saved);
        Assert.Equal(saved, SaveSerializer.Serialize(loaded));
        for (int i = 0; i < 1500; i++)
        {
            game.Advance();
            loaded.Advance();
        }
        Assert.Equal(SaveSerializer.Serialize(game), SaveSerializer.Serialize(loaded));

        JsonNode broken = JsonNode.Parse(saved)!;
        broken["Village"]!["Bandits"]![0]!["Health"] = 900;
        Assert.Throws<SaveFormatException>(() => SaveSerializer.Deserialize(broken.ToJsonString()));
    }

    private static GameState CreateRichVillage(int residents)
    {
        GameState game = GameState.NewGame(42);
        while (game.Residents.Count < residents) StartingVillage.AddResident(game, game.Map.Start with { Y = game.Map.Start.Y + 2 });
        game.Stock[Resource.Bread] = 400;
        game.Stock[Resource.Coal] = 100;
        game.NameSuccessor(game.Residents[1]);
        return game;
    }

    /// <param name="onlyMeek">Whether there is nobody who defends themselves on their own.</param>
    private static (GameState Game, BanditCamp Camp) CreateCamp(int residents, bool onlyMeek = false)
    {
        GameState game = CreateRichVillage(residents);
        if (onlyMeek)
        {
            JsonNode save = JsonNode.Parse(SaveSerializer.Serialize(game))!;
            foreach (JsonNode? resident in save["Village"]!["Residents"]!.AsArray()) resident!["Traits"] = new JsonArray((int)Trait.Greedy);
            game = SaveSerializer.Deserialize(save.ToJsonString());
        }
        BanditBehavior.PitchCamp(game);
        Assert.NotNull(game.Camp);
        return (game, game.Camp!);
    }

    private static void AdvanceToDemand(GameState game)
    {
        while (!game.Camp!.IsDemanding) AdvanceSafely(game);
    }

    private static RaidEnded RunRaid(GameState game, BanditCamp camp)
    {
        if (!camp.IsRaiding) camp.NextRaidTick = game.Date.Tick + 1;
        for (int i = 0; i < 4000; i++)
        {
            AdvanceSafely(game);
            if (game.TakeNews().OfType<RaidEnded>().FirstOrDefault() is { } end) return end;
        }
        throw new InvalidOperationException("The raid does not end.");
    }

    /// <summary>One tick without hunger, cold and wild animals, so that only the bandits matter.</summary>
    private static void AdvanceSafely(GameState game)
    {
        foreach (Animal animal in game.Animals.ToList()) game.RemoveAnimal(animal);
        game.Stock[Resource.Bread] = Math.Max(game.Stock[Resource.Bread], 200);
        game.Stock[Resource.Coal] = Math.Max(game.Stock[Resource.Coal], 60);
        game.Advance();
    }
}
