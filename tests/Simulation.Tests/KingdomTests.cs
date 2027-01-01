using System.Text.Json.Nodes;
using Crownless.Simulation.Combat;
using Crownless.Simulation.Economy;
using Crownless.Simulation.Neighbors;
using Crownless.Simulation.People;
using Crownless.Simulation.Realms;
using Crownless.Simulation.Saving;
using Crownless.Simulation.Time;
using Xunit;

namespace Crownless.Simulation.Tests;

/// <summary>Foreign kingdoms: emergence, envoys, armies against your village and against your vassals.</summary>
public class KingdomTests
{
    private static readonly Lazy<string> World = new(() => SaveSerializer.Serialize(GameState.NewGame(42)));

    /// <summary>An army of six is about to attack. The march takes time, so it happens only once for all tests.</summary>
    private static readonly Lazy<string> Siege = new(() =>
    {
        (GameState game, Kingdom kingdom, _, _) = Start();
        InvasionBehavior.Prepare(game, kingdom, 6);
        RunUntil(game, () => game.Invasion!.State == InvasionState.Attacking, 20);
        return SaveSerializer.Serialize(game);
    });

    /// <summary>The nearest village rules over the second nearest.</summary>
    internal static (GameState Game, Kingdom Kingdom, Neighbor Capital, Neighbor Vassal) Start(int residents = 4)
    {
        GameState game = SaveSerializer.Deserialize(World.Value);
        game.Stock[Resource.Bread] = 3000;
        game.Stock[Resource.Gold] = 100;
        while (game.Residents.Count < residents) game.AddResident(StartingVillage.CreatePerson(game, game.Leader!.Tile));
        List<Neighbor> near = game.Neighbors.OrderBy(n => (game.GetTravelDays(n), n.Id)).ToList();
        foreach (Neighbor village in near)
        {
            village.HouseCount = Math.Max(village.HouseCount, Math.Min(village.Plots.Count, 8));
            village.Residents = Math.Min(32, village.HouseCount * Neighbor.ResidentsPerHouse);
            village.Stock[Resource.Bread] = 3000;
        }
        // Loading puts the added houses onto the map, so that nobody walks through them.
        game = SaveSerializer.Deserialize(SaveSerializer.Serialize(game));
        near = near.Select(n => game.FindNeighbor(n.Id)!).ToList();
        near[0].Stock[Resource.Swords] = 3;
        near[0].Stock[Resource.Bows] = 1;
        near[1].Stock[Resource.Swords] = near[1].Stock[Resource.Bows] = 0;
        var kingdom = new Kingdom { CapitalId = near[0].Id, Color = 0 };
        game.AddKingdom(kingdom);
        near[1].Fealty = new Fealty { LordId = near[0].Id, Bond = new Vassalage { Loyalty = 50 } };
        game.TakeNews();
        return (game, kingdom, near[0], near[1]);
    }

    internal static (GameState Game, Neighbor Capital) StartSiege()
    {
        GameState game = SaveSerializer.Deserialize(Siege.Value);
        return (game, game.FindNeighbor(game.Invasion!.KingdomId)!);
    }

    internal static List<News> RunUntil(GameState game, Func<bool> isDone, int maxDays)
    {
        var news = new List<News>();
        for (int i = 0; i < maxDays * GameDate.TicksPerDay && !isDone(); i++)
        {
            game.Advance();
            news.AddRange(game.TakeNews());
        }
        Assert.True(isDone());
        return news;
    }

    internal static Envoy ReceiveEnvoy(GameState game, Kingdom kingdom)
    {
        Assert.True(EnvoyBehavior.TrySend(game, kingdom));
        List<News> news = RunUntil(game, () => game.Envoy is { IsWaiting: true }, 4);
        Assert.Contains(new EnvoyArrived(game.FindNeighbor(kingdom.CapitalId)!.Name), news);
        return game.Envoy!;
    }

    /// <summary>The army sets out without having to gather first.</summary>
    internal static March SetOff(GameState game, Kingdom kingdom, Neighbor target, bool isWar)
    {
        Assert.True(MarchBehavior.TryStart(game, kingdom, target, isWar));
        kingdom.March = new March { VillageId = target.Id, IsWar = isWar, StartsTick = 0, Route = kingdom.March!.Route };
        MarchBehavior.Update(game);
        Assert.True(kingdom.March!.HasStarted);
        return kingdom.March;
    }

    /// <summary>Lets days pass for the kingdoms only.</summary>
    private static void Rule(GameState game, int days, Action? check = null)
    {
        for (int i = 0; i < days; i++)
        {
            KingdomBehavior.StartDay(game);
            check?.Invoke();
        }
    }

    [Fact]
    public void NobodyAttacksInTheFirstTwoYears()
    {
        GameState game = SaveSerializer.Deserialize(World.Value);
        Rule(game, 500);
        Assert.Empty(game.Kingdoms);
        Assert.Equal(2 * GameDate.TicksPerYear, game.TruceTick);
    }

    [Fact]
    public void TheStrongestVillageFoundsAKingdom()
    {
        GameState game = SaveSerializer.Deserialize(World.Value);
        game.TruceTick = 0;
        foreach (Neighbor village in game.Neighbors) village.Residents = Math.Min(village.Residents, 16);
        Neighbor strongest = game.Neighbors.MaxBy(n => n.Plots.Count)!;
        strongest.HouseCount = strongest.Plots.Count;
        strongest.Residents = strongest.HouseCount * Neighbor.ResidentsPerHouse;
        while (game.Kingdoms.Count == 0) KingdomBehavior.StartDay(game);

        Kingdom kingdom = game.Kingdoms[0];
        Neighbor vassal = game.VassalsOf(kingdom).Single();
        Assert.Equal(strongest.Id, kingdom.CapitalId);
        Assert.Equal(30, vassal.Fealty!.Bond.Loyalty);
        Assert.Same(kingdom, game.KingdomOf(vassal));
        Assert.Same(kingdom, game.KingdomOf(strongest));
        Assert.Contains(new KingdomFounded(strongest.Name, vassal.Name), game.TakeNews());
    }

    [Fact]
    public void KingdomsStayLimitedAndOneVillageStaysFree()
    {
        GameState game = SaveSerializer.Deserialize(World.Value);
        game.TruceTick = 0;
        var random = new GameRandom(1);
        Rule(game, 3000, () =>
        {
            Assert.InRange(game.Kingdoms.Count, 0, Kingdom.MaxCount);
            Assert.All(game.Kingdoms, k => Assert.InRange(game.VassalsOf(k).Count(), 1, Kingdom.MaxVassals));
            Assert.Contains(game.Neighbors, n => game.KingdomOf(n) is null);
            Assert.All(game.Neighbors, n => Assert.True(n.Fealty is null || game.FindKingdom(n.Id) is null));
            // Without the time in between there would soon be no people left.
            foreach (Neighbor village in game.Neighbors)
            {
                village.WoundedFighters = 0;
                village.Residents = 10 + random.Next(village.HouseCount * Neighbor.ResidentsPerHouse - 9);
            }
            game.Envoy = null;
            foreach (Kingdom kingdom in game.Kingdoms) kingdom.NextConquestTick = 0;
            game.NextFoundingTick = 0;
        });
        Assert.Contains(game.TakeNews(), n => n is KingdomFounded);
    }

    [Fact]
    public void ACapitalBuysArmsWithItsGold()
    {
        (GameState game, _, Neighbor capital, Neighbor vassal) = Start();
        vassal.Stock[Resource.Gold] = 0;
        capital.Stock[Resource.Swords] = capital.Stock[Resource.Bows] = 0;
        capital.Stock[Resource.Gold] = 40;
        Rule(game, 1);
        Assert.Equal(2, capital.Stock[Resource.Swords]);
        Assert.Equal(10, capital.Stock[Resource.Gold]);

        // It does not equip more than seven out of ten fighters.
        capital.Stock[Resource.Gold] = 10_000;
        Rule(game, 1);
        Assert.Equal((int)(capital.Fighters * 0.7), capital.Stock[Resource.Swords]);
        Assert.True(capital.Stock[Resource.Gold] > 9000);
    }

    [Fact]
    public void TheNextKingdomTakesItsTime()
    {
        GameState game = SaveSerializer.Deserialize(World.Value);
        game.TruceTick = 0;
        while (game.Kingdoms.Count == 0) KingdomBehavior.StartDay(game);
        Assert.Equal(game.Date.Tick + 30 * GameDate.TicksPerDay, game.NextFoundingTick);
        for (int i = 0; i < 300; i++) KingdomBehavior.StartDay(game);
        Assert.Single(game.Kingdoms);
    }

    [Fact]
    public void AnArmyGrowsWithYourVillage()
    {
        (GameState small, Kingdom first, _, _) = Start(12);
        Assert.Equal(7, InvasionBehavior.GetArmySize(small, first));
        // More of them come against rebels.
        Assert.Equal(8, InvasionBehavior.GetArmySize(small, first, isPunishment: true));

        (GameState large, Kingdom second, Neighbor capital, _) = Start(100);
        int size = InvasionBehavior.GetArmySize(large, second);
        Assert.InRange(size, 24, 50);
        capital.Residents = 400;
        Assert.Equal(50, InvasionBehavior.GetArmySize(large, second));
    }

    [Fact]
    public void ForeignVassalsPayTheirLord()
    {
        (GameState game, _, Neighbor capital, Neighbor vassal) = Start();
        vassal.Stock[Resource.Gold] = 100;
        capital.Stock[Resource.Swords] = capital.Fighters;
        int gold = capital.Stock[Resource.Gold];
        Rule(game, 1);
        Assert.Equal(90, vassal.Stock[Resource.Gold]);
        Assert.Equal(gold + 10, capital.Stock[Resource.Gold]);

        vassal.Fealty!.Bond.Loyalty = 20;
        Rule(game, 1);
        Assert.Equal(90, vassal.Stock[Resource.Gold]);
    }

    [Fact]
    public void UnhappyForeignVassalsRevoltAndTheKingdomFalls()
    {
        (GameState game, _, Neighbor capital, Neighbor vassal) = Start();
        capital.WoundedFighters = 100;
        for (int i = 0; i < 500 && vassal.Fealty is { } fealty; i++)
        {
            fealty.Bond.Loyalty = 0;
            KingdomBehavior.StartDay(game);
        }
        Assert.Null(vassal.Fealty);
        Assert.Empty(game.Kingdoms);
        List<News> news = game.TakeNews().ToList();
        Assert.Contains(new KingdomLostVillage(capital.Name, vassal.Name), news);
        Assert.Contains(new KingdomFell(capital.Name), news);
    }

    [Fact]
    public void AStrongLordCrushesARevolt()
    {
        (GameState game, Kingdom kingdom, Neighbor capital, Neighbor vassal) = Start();
        vassal.WoundedFighters = 100;
        vassal.Fealty!.Bond.Loyalty = 0;
        while (vassal.Fealty.Bond.Loyalty < 20) KingdomBehavior.StartDay(game);
        Assert.Same(kingdom, game.KingdomOf(vassal));
        Assert.Contains(new KingdomCrushedRevolt(capital.Name, vassal.Name), game.TakeNews());
    }

    [Fact]
    public void PayingTheEnvoyBringsAYearOfPeace()
    {
        (GameState game, Kingdom kingdom, Neighbor capital, _) = Start();
        Envoy envoy = ReceiveEnvoy(game, kingdom);
        Assert.Contains(envoy.Demand, g => g.Resource == Resource.Bread);
        Assert.True(envoy.Gift.Sum(g => g.Amount) < envoy.Demand.Sum(g => g.Amount) / 2);
        int bread = game.Stock[Resource.Bread], theirs = capital.Stock[Resource.Bread], demanded = envoy.Demand.First(g => g.Resource == Resource.Bread).Amount;

        Assert.True(game.TryAnswer(EnvoyAnswer.Pay));
        Assert.Equal(bread - demanded, game.Stock[Resource.Bread]);
        Assert.Equal(theirs + demanded, capital.Stock[Resource.Bread]);
        Assert.Equal(game.Date.Tick + GameDate.TicksPerYear, kingdom.PeaceUntilTick);
        Assert.False(game.TryAnswer(EnvoyAnswer.Refuse));
        RunUntil(game, () => game.Envoy is null, 4);
        Assert.Null(game.Invasion);
    }

    [Fact]
    public void AGiftOnlyBuysTime()
    {
        (GameState game, Kingdom kingdom, _, _) = Start();
        IReadOnlyList<Goods> first = ReceiveEnvoy(game, kingdom).Gift;
        Assert.True(game.TryAnswer(EnvoyAnswer.Gift));
        Assert.Equal(game.Date.Tick + 12 * GameDate.TicksPerDay, kingdom.PeaceUntilTick);
        RunUntil(game, () => game.Envoy is null, 4);
        // Next time they demand more for this too.
        Assert.True(ReceiveEnvoy(game, kingdom).Gift.Sum(g => g.Amount) > first.Sum(g => g.Amount));
    }

    [Fact]
    public void WithoutTheGoodsThereIsNoDeal()
    {
        (GameState game, Kingdom kingdom, _, _) = Start();
        ReceiveEnvoy(game, kingdom);
        game.Stock[Resource.Gold] = 0;
        Assert.False(game.CanAnswer(EnvoyAnswer.Pay));
        Assert.False(game.TryAnswer(EnvoyAnswer.Pay));
        Assert.True(game.CanAnswer(EnvoyAnswer.Refuse));
        Assert.True(game.Envoy!.IsWaiting);
    }

    [Fact]
    public void IgnoringTheEnvoyIsARefusal()
    {
        (GameState game, Kingdom kingdom, Neighbor capital, _) = Start();
        int size = ReceiveEnvoy(game, kingdom).ArmySize;
        List<News> news = RunUntil(game, () => game.Invasion is not null, 3);
        Assert.Equal(size, game.Invasion!.Size);
        Assert.Contains(new InvasionAnnounced(capital.Name, size, 3 + game.GetTravelDays(capital)), news);
        Assert.True(game.Envoy is null or { IsLeaving: true });
    }

    [Fact]
    public void AStrongVillageIsLeftAloneUnlessItAttacked()
    {
        (GameState game, Kingdom kingdom, _, Neighbor vassal) = Start(20);
        foreach (Resident resident in game.Residents.Where(r => !r.IsLeader))
        {
            resident.Soldier = SoldierKind.Swordsman;
            resident.Training = Barracks.TrainingTicks;
        }
        Assert.False(EnvoyBehavior.TrySend(game, kingdom));
        kingdom.PeaceUntilTick = GameDate.TicksPerYear;
        KingdomBehavior.Provoke(game, vassal);
        Assert.Equal(game.Date.Tick, kingdom.PeaceUntilTick);
        Assert.True(EnvoyBehavior.TrySend(game, kingdom));
    }

    [Fact]
    public void AStarvingVillageIsLeftAloneUnlessItAttacked()
    {
        (GameState game, Kingdom kingdom, _, _) = Start(20);
        game.Stock[Resource.Bread] = 20;
        game.Stock[Resource.Wood] = 500;
        Assert.False(EnvoyBehavior.TrySend(game, kingdom));
        kingdom.IsAngry = true;
        Assert.True(EnvoyBehavior.TrySend(game, kingdom));
    }

    [Fact]
    public void AFoundingBecomesMoreLikely()
    {
        // Without a kingdom, one emerges after a few seasons at the latest, however the dice fall.
        for (ulong seed = 0; seed < 20; seed++)
        {
            JsonNode save = JsonNode.Parse(World.Value)!;
            save["Tick"] = GameDate.TicksPerYear * 3;
            save["Village"]!["Random"] = seed;
            GameState game = SaveSerializer.Deserialize(save.ToJsonString());
            game.TruceTick = 0;
            // It may fall apart again soon.
            bool hasEmerged = false;
            Rule(game, 25, () => hasEmerged |= game.Kingdoms.Count > 0);
            Assert.True(hasEmerged);
        }
    }

    [Fact]
    public void NoEnvoyComesShortlyBeforeWinter()
    {
        (GameState game, Kingdom kingdom, _, _) = Start();
        JsonNode save = JsonNode.Parse(SaveSerializer.Serialize(game))!;
        save["Tick"] = 3 * GameDate.TicksPerSeason - 4 * GameDate.TicksPerDay;
        game = SaveSerializer.Deserialize(save.ToJsonString());
        Assert.False(EnvoyBehavior.TrySend(game, game.Kingdoms[0]));
    }

    [Fact]
    public void TheArmyIsMissingAtHome()
    {
        (GameState game, Kingdom kingdom, Neighbor capital, Neighbor vassal) = Start();
        int fighters = capital.Fighters + vassal.Fighters;
        InvasionBehavior.Prepare(game, kingdom, 6);
        Assert.Equal(fighters, capital.Fighters + vassal.Fighters);
        RunUntil(game, () => game.Invasion!.State == InvasionState.Marching, 4);
        Assert.Equal(6, game.Invaders.Count());
        Assert.Equal(6, capital.AwayFighters + vassal.AwayFighters);
        // A village can still get weapons until departure.
        Assert.InRange(game.Invaders.Count(i => i.Weapon != Weapon.None), 4, 6);
        Assert.Equal(0, capital.Stock[Resource.Swords]);
    }

    [Fact]
    public void AnUndefendedVillageIsSacked()
    {
        (GameState game, Neighbor capital) = StartSiege();
        int bread = game.Stock[Resource.Bread], theirs = capital.Stock[Resource.Bread];
        List<News> news = RunUntil(game, () => game.Invasion!.State == InvasionState.Returning, 4);
        VillageSacked sacked = Assert.Single(news.OfType<VillageSacked>());
        Assert.Equal(capital.Name, sacked.Kingdom);
        Assert.NotEmpty(sacked.Lost);
        Assert.InRange(game.Stock[Resource.Bread], bread / 2, bread - 1);
        Assert.True(capital.Stock[Resource.Bread] > theirs);
        // Nothing happens to anyone who does not resist.
        Assert.Equal(4, game.Residents.Count);
        Assert.True(game.Kingdoms[0].PeaceUntilTick >= game.Date.Tick + GameDate.TicksPerYear - 1);

        RunUntil(game, () => game.Invasion is null, 12);
        Assert.Empty(game.Invaders);
        Assert.Equal(0, game.Neighbors.Sum(n => n.AwayFighters));
        Assert.True(capital.Stock[Resource.Swords] >= 3);
    }

    [Fact]
    public void TheMilitiaCanRepelAnArmy()
    {
        (GameState game, Neighbor capital) = StartSiege();
        while (game.Residents.Count < 26) game.AddResident(StartingVillage.CreatePerson(game, game.Leader!.Tile));
        foreach (Resident resident in game.Residents) resident.Satiety = resident.Warmth = Resident.MaxNeed;
        int before = capital.Residents;
        float reputation = game.Reputation, loyalty = game.VassalsOf(game.Kingdoms[0]).Single().Fealty!.Bond.Loyalty;
        game.CallMilitia();
        List<News> news = RunUntil(game, () => game.Invasion!.State == InvasionState.Returning, 4);

        InvasionRepelled repelled = Assert.Single(news.OfType<InvasionRepelled>());
        Assert.Equal(capital.Name, repelled.Kingdom);
        Assert.Equal(repelled.Captives, game.Captives.Count);
        Assert.All(game.Captives, c => Assert.True(!c.IsOurs && c.EndTick > game.Date.Tick));
        Assert.True(capital.Residents < before);
        Assert.True(game.Reputation > reputation);
        Assert.True(game.VassalsOf(game.Kingdoms[0]).Single().Fealty!.Bond.Loyalty < loyalty - 10);
        Assert.True(game.Kingdoms[0].PeaceUntilTick > game.Date.Tick + GameDate.TicksPerYear);
        // Continue without a crash until everyone is gone.
        RunUntil(game, () => game.Invasion is null, 12);
    }

    [Fact]
    public void TakingTheCapitalEndsKingdomAndInvasion()
    {
        (GameState game, Neighbor capital) = StartSiege();
        Neighbor vassal = game.VassalsOf(game.Kingdoms[0]).Single();
        RealmBehavior.Subjugate(game, capital);
        Assert.Empty(game.Kingdoms);
        Assert.Null(vassal.Fealty);
        Assert.NotNull(capital.Vassalage);
        List<News> news = RunUntil(game, () => game.Invasion is null, 15);
        Assert.DoesNotContain(news, n => n is VillageSacked);
        Assert.Equal(0, capital.AwayFighters);
    }

    [Fact]
    public void AVillageWithALordDoesNotNegotiate()
    {
        (GameState game, _, Neighbor capital, Neighbor vassal) = Start();
        vassal.Relation = 100;
        game.Leader!.Tile = vassal.Square.First();
        Assert.Equal(0, game.GetConsent(vassal).Chance);
        Assert.Equal(NegotiationProblem.HasLord, game.CheckNegotiation(vassal));
        Assert.Equal(NegotiationProblem.HasLord, game.CheckNegotiation(capital));
        // Anyone unhappy with their lord listens.
        vassal.Fealty!.Bond.Loyalty = 10;
        Assert.Equal(NegotiationProblem.None, game.CheckNegotiation(vassal));
        while (vassal.Vassalage is null)
        {
            vassal.NextTalkTick = 0;
            vassal.Relation = 100;
            game.TryNegotiate(vassal);
        }
        Assert.Null(vassal.Fealty);
        Assert.Empty(game.Kingdoms);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ArmiesMarchAgainstYourVassals(bool isStrong)
    {
        (GameState game, Kingdom kingdom, Neighbor capital, _) = Start();
        Neighbor mine = game.Neighbors.First(n => game.KingdomOf(n) is null);
        RealmBehavior.Subjugate(game, mine);
        SetOff(game, kingdom, mine, isWar: false);
        if (isStrong) mine.WoundedFighters = 100;
        else mine.Residents = 200;
        float loyalty = mine.Vassalage!.Loyalty;
        game.TakeNews();
        while (!kingdom.March!.IsReturning) MarchBehavior.Update(game);

        if (isStrong)
        {
            Assert.Null(mine.Vassalage);
            Assert.Same(kingdom, game.KingdomOf(mine));
            Assert.Contains(new VassalTaken(capital.Name, mine.Name), game.TakeNews());
        }
        else
        {
            Assert.Equal(loyalty, mine.Vassalage!.Loyalty);
            Assert.Contains(new VassalDefended(capital.Name, mine.Name, HadHelp: false), game.TakeNews());
        }
    }

    [Fact]
    public void KingdomsMoveEventually()
    {
        (GameState game, Kingdom kingdom, _, _) = Start(9);
        game.TruceTick = 0;
        for (int i = 0; i < 100; i++) KingdomBehavior.StartDay(game);
        Assert.Null(game.Envoy);
        game.AddResident(StartingVillage.CreatePerson(game, game.Leader!.Tile));
        for (int i = 0; i < 500 && game.Envoy is null; i++) KingdomBehavior.StartDay(game);
        Assert.Equal(kingdom.CapitalId, game.Envoy!.KingdomId);
    }

    [Fact]
    public void ASavedInvasionGoesOnTheSame()
    {
        (GameState game, _) = StartSiege();
        while (game.Residents.Count < 14) game.AddResident(StartingVillage.CreatePerson(game, game.Leader!.Tile));
        game.CallMilitia();
        for (int i = 0; i < 100; i++) game.Advance();
        string save = SaveSerializer.Serialize(game);
        GameState copy = SaveSerializer.Deserialize(save);
        Assert.Equal(save, SaveSerializer.Serialize(copy));
        for (int i = 0; i < 600; i++)
        {
            game.Advance();
            copy.Advance();
        }
        Assert.Equal(SaveSerializer.Serialize(game), SaveSerializer.Serialize(copy));
    }

    [Fact]
    public void ASavedEnvoyStillWaits()
    {
        (GameState game, Kingdom kingdom, _, _) = Start();
        ReceiveEnvoy(game, kingdom);
        string save = SaveSerializer.Serialize(game);
        GameState copy = SaveSerializer.Deserialize(save);
        Assert.Equal(save, SaveSerializer.Serialize(copy));
        Assert.True(copy.TryAnswer(EnvoyAnswer.Pay));
    }

    [Fact]
    public void OldSavesGetAYearOfTruce()
    {
        JsonNode save = JsonNode.Parse(World.Value)!;
        save["Version"] = 20;
        save["Tick"] = 5 * GameDate.TicksPerYear;
        JsonObject village = save["Village"]!.AsObject();
        foreach (string name in new[] { "Kingdoms", "Envoy", "Invasion", "TruceTick", "NextFoundingTick" }) village.Remove(name);
        foreach (JsonNode? neighbor in village["Neighbors"]!.AsArray()) neighbor!.AsObject().Remove("Fealty");
        GameState game = SaveSerializer.Deserialize(save.ToJsonString());
        Assert.Empty(game.Kingdoms);
        Assert.Equal(6 * GameDate.TicksPerYear, game.TruceTick);
    }

    [Theory]
    [InlineData("CapitalId", 999)]
    [InlineData("Color", 7)]
    [InlineData("Payments", -1)]
    public void BrokenKingdomsAreRejected(string field, int value)
    {
        (GameState game, _, _, _) = Start();
        JsonNode save = JsonNode.Parse(SaveSerializer.Serialize(game))!;
        save["Village"]!["Kingdoms"]![0]![field] = value;
        Assert.Throws<SaveFormatException>(() => SaveSerializer.Deserialize(save.ToJsonString()));
    }
}
