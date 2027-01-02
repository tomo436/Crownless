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

/// <summary>Ambushes on caravans, raids on neighbouring villages and squads as escorts.</summary>
public class AmbushTests
{
    private const int MaxDays = 20;

    /// <summary>A village in spring of the given year with a trading post and this many soldiers.</summary>
    private static (GameState Game, Structure Post, Neighbor Village) Start(int soldiers = 0, int year = 2, int seed = 42)
    {
        GameState start = GameState.NewGame(seed);
        while (start.Residents.Count < 8 + soldiers) StartingVillage.AddResident(start, start.Leader!.Tile);
        Player.BuildFinished(start, StructureKind.TradingPost);
        start.Stock[Resource.Stone] = StructureInfo.Get(StructureKind.Barracks).StoneCost;
        if (soldiers > 0) Player.BuildFinished(start, StructureKind.Barracks);
        JsonNode save = JsonNode.Parse(SaveSerializer.Serialize(start))!;
        save["Tick"] = (year - 1L) * GameDate.TicksPerYear + 1;
        GameState game = SaveSerializer.Deserialize(save.ToJsonString());
        game.Stock[Resource.Bread] = 400;
        game.Stock[Resource.Wood] = 200;
        game.Stock[Resource.Gold] = 100;
        game.Stock[Resource.Swords] = game.Stock[Resource.Bows] = 4;
        for (int i = 0; i < soldiers; i++)
        {
            Structure barracks = game.Map.Structures.First(s => s.Kind == StructureKind.Barracks);
            Assert.Equal(RecruitProblem.None, game.Recruit(barracks, i % 2 == 0 ? SoldierKind.Swordsman : SoldierKind.Archer));
        }
        foreach (Resident soldier in game.Residents.Where(r => r.Soldier != SoldierKind.None))
        {
            soldier.Training = Barracks.TrainingTicks - Barracks.DrillTicks;
            Barracks.CompleteDrill(game, soldier);
        }
        Barracks.Update(game);
        game.NextCampTick = long.MaxValue;
        return (game, game.Map.Structures.First(s => s.Kind == StructureKind.TradingPost), game.Neighbors.MinBy(n => (game.GetTravelDays(n), n.Id))!);
    }

    private static CaravanPlan Plan(Neighbor village, int escort = 0, int gold = 20) => new(village.Id, 2, [new Goods(Resource.Wood, 60)], [], gold, EscortId: escort);

    private static List<News> RunUntil(GameState game, Func<bool> isReached)
    {
        var news = new List<News>();
        for (int i = 0; i < MaxDays * GameDate.TicksPerDay; i++)
        {
            if (isReached()) return news;
            game.Advance();
            news.AddRange(game.TakeNews());
        }
        throw new InvalidOperationException("Takes too long.");
    }

    /// <summary>Sends out a caravan and makes it run into an ambush on the way there.</summary>
    private static (Caravan Caravan, List<News> News) SendIntoAmbush(GameState game, Structure post, CaravanPlan plan)
    {
        Assert.Equal(CaravanProblem.None, game.SendCaravan(post, plan));
        Caravan caravan = game.Caravans[^1];
        RunUntil(game, () => caravan.State == CaravanState.Outbound);
        caravan.AmbushStep = 50;
        List<News> news = RunUntil(game, () => caravan.IsUnderAttack);
        return (caravan, news);
    }

    private static List<News> Finish(GameState game, Caravan caravan) => RunUntil(game, () => !caravan.IsUnderAttack);

    /// <summary>Everything there is, including what the thieves hold.</summary>
    private static int CountWood(GameState game) => game.Stock[Resource.Wood] + game.Caravans.Sum(c => c.Cargo[Resource.Wood])
        + game.Bandits.Sum(b => b.Carrying is { Resource: Resource.Wood } goods ? goods.Amount : 0);

    [Fact]
    public void TheRoadsAreSafeInTheFirstYear()
    {
        (GameState game, _, Neighbor village) = Start(year: 1);
        Assert.Equal(0, game.GetDanger(Plan(village)).Percent);
        (game, _, village) = Start(year: 2);
        Assert.InRange(game.GetDanger(Plan(village)).Percent, 20, 60);
        Assert.Equal(0, game.GetDanger(new CaravanPlan(village.Id, 1, [], [])).Percent);
    }

    [Fact]
    public void WealthAndACampRaiseTheDangerAndSoldiersLowerIt()
    {
        (GameState game, _, Neighbor village) = Start(soldiers: 4);
        int usual = game.GetDanger(Plan(village)).Percent;
        Assert.True(game.GetDanger(Plan(village, gold: 100)).Percent > usual);
        Assert.True(game.GetDanger(Plan(village, gold: 100)).Count > game.GetDanger(Plan(village, gold: 0)).Count - 1);
        Assert.True(game.GetDanger(Plan(village, escort: game.Squads[0].Id)).Percent < usual);
        BanditBehavior.PitchCamp(game);
        Assert.NotNull(game.Camp);
        Assert.True(game.GetDanger(Plan(village)).Percent > usual);
    }

    [Fact]
    public void WithoutEscortGoodsAreStolenButNobodyIsHurt()
    {
        (GameState game, Structure post, Neighbor village) = Start();
        int wood = CountWood(game);
        (Caravan caravan, List<News> news) = SendIntoAmbush(game, post, Plan(village));
        Assert.Equal(caravan.AmbushSize, news.OfType<CaravanAmbushed>().Single().Count);
        Assert.All(game.Bandits, b => Assert.Equal(caravan.Id, b.CaravanId));
        List<TilePos> places = game.GetMembers(caravan).Select(m => m.Destination).ToList();

        AmbushEnded end = Finish(game, caravan).OfType<AmbushEnded>().Single();
        Assert.Equal(places, game.GetMembers(caravan).Select(m => m.Tile));
        Assert.NotEmpty(end.Lost);
        Assert.False(end.TurnsBack);
        Assert.True(CountWood(game) == wood);
        Assert.All(game.GetMembers(caravan), m => Assert.True(m.Health > 95 && !m.IsWounded));

        CaravanTraded trade = RunUntil(game, () => caravan.State == CaravanState.Resting).OfType<CaravanTraded>().Single();
        Assert.True(trade.Result.Sold.Sum(g => g.Amount) < 60);
        Assert.Empty(game.Bandits);
    }

    [Fact]
    public void WhoLosesEverythingTurnsBack()
    {
        (GameState game, Structure post, Neighbor village) = Start();
        (Caravan caravan, _) = SendIntoAmbush(game, post, new CaravanPlan(village.Id, 1, [new Goods(Resource.Wood, 20)], []));
        AmbushEnded end = Finish(game, caravan).OfType<AmbushEnded>().Single();
        Assert.True(end.TurnsBack);
        Assert.Equal([new Goods(Resource.Wood, 20)], end.Lost);
        Assert.Equal(CaravanState.Returning, caravan.State);
        RunUntil(game, () => game.Caravans.Count == 0);
        Assert.Null(village.LastVisit);
        Assert.All(game.Residents, r => Assert.False(r.IsTravelling));
    }

    [Fact]
    public void SoldiersDefendTheCargo()
    {
        int saved = 0, dead = 0;
        for (int seed = 1; seed <= 6; seed++)
        {
            (GameState game, Structure post, Neighbor village) = Start(soldiers: 4, seed: seed);
            int people = game.Residents.Count;
            (Caravan caravan, _) = SendIntoAmbush(game, post, Plan(village, escort: game.Squads[0].Id));
            List<News> news = Finish(game, caravan);
            if (news.OfType<AmbushEnded>().Single().Lost.Count == 0) saved++;
            RunUntil(game, () => game.Caravans.Count == 0);
            dead += people - game.Residents.Count;
        }
        Assert.InRange(saved, 5, 6);
        Assert.InRange(dead, 0, 3);
    }

    [Fact]
    public void EscortTravelsAlongAndIsFreeAgainAfterwards()
    {
        (GameState game, Structure post, Neighbor village) = Start(soldiers: 4, year: 1);
        Squad squad = game.Squads[0];
        CaravanPlan plan = Plan(village, escort: squad.Id);
        Assert.Equal(6, game.CountPeople(plan));
        int food = game.Stock.Food;
        Assert.Equal(CaravanProblem.None, game.SendCaravan(post, plan));
        Assert.Equal(food - game.CountProvisions(village, 6), game.Stock.Food);
        Caravan caravan = game.Caravans[0];
        Assert.True(squad.IsEscorting);
        Assert.Equal(6, game.GetMembers(caravan).Count());

        // No order applies until the return.
        Assert.Equal(OrderResult.Travelling, game.Send(squad, game.Map.Start));
        Assert.Equal(OrderResult.Travelling, game.Hold(squad));
        game.Retreat(squad);
        Assert.Equal(SquadOrder.Hold, squad.Order);
        Resident soldier = game.GetMembers(squad).First();
        game.Discharge(soldier);
        Assert.NotEqual(SoldierKind.None, soldier.Soldier);

        RunUntil(game, () => caravan.State == CaravanState.Resting);
        Assert.All(game.GetMembers(squad), m => Assert.True(m.IsTravelling && village.DistanceTo(m.Tile) <= 6, $"{village.DistanceTo(m.Tile)}"));
        RunUntil(game, () => game.Caravans.Count == 0);
        Assert.False(squad.IsEscorting);
        Assert.All(game.GetMembers(squad), m => Assert.True(m is { IsTravelling: false, IsEscort: false, CaravanId: 0 } && post.DistanceTo(m.Tile) <= 14));
        Assert.Equal(OrderResult.Ok, game.Send(squad, game.Leader!.Tile));
        Assert.Equal(4, game.GetMembers(squad).Count());
    }

    [Fact]
    public void EscortsDoNotWalkOnTopOfEachOther()
    {
        (GameState game, Structure post, Neighbor village) = Start(soldiers: 4, year: 1);
        game.SendCaravan(post, Plan(village, escort: game.Squads[0].Id));
        RunUntil(game, () => game.Caravans[0].State == CaravanState.Outbound);
        for (int i = 0; i < GameDate.TicksPerDay; i++) game.Advance();
        List<TilePos> tiles = game.GetMembers(game.Caravans[0]).Select(m => m.Tile).ToList();
        Assert.True(tiles.Distinct().Count() >= 5, string.Join(" ", tiles));
        Assert.All(tiles, t => Assert.True(Fighting.Distance(t, tiles[0]) <= 20));
    }

    [Fact]
    public void MilitiaCanEscortToo()
    {
        (GameState game, Structure post, Neighbor village) = Start();
        while (game.Residents.Count < 12) StartingVillage.AddResident(game, game.Leader!.Tile);
        game.CallMilitia();
        game.Dismiss(game.Squads[^1]);
        Squad squad = game.Squads[0];
        (Caravan caravan, _) = SendIntoAmbush(game, post, Plan(village, escort: squad.Id));
        game.Dismiss(squad);
        Assert.Contains(squad, game.Squads);
        Assert.Contains(Finish(game, caravan), n => n is AmbushEnded);
        RunUntil(game, () => game.Caravans.Count == 0);
        Assert.All(game.Residents, r => Assert.False(r.IsEscort || r.IsTravelling));
    }

    [Fact]
    public void AnEscortMustBeReady()
    {
        (GameState game, Structure post, Neighbor village) = Start(soldiers: 4, year: 1);
        Squad squad = game.Squads[0];
        Assert.Equal(CaravanProblem.NoEscort, game.CheckCaravan(post, Plan(village, escort: 9)));
        squad.IsRouted = true;
        Assert.Equal(CaravanProblem.NoEscort, game.CheckCaravan(post, Plan(village, escort: squad.Id)));
        squad.IsRouted = false;
        Structure second = Player.BuildFinished(game, StructureKind.TradingPost);
        game.SendCaravan(post, Plan(village, escort: squad.Id));
        Assert.Equal(CaravanProblem.NoEscort, game.CheckCaravan(second, Plan(village, escort: squad.Id)));

        Assert.True(game.TryCancel(game.Caravans[0]));
        Assert.False(squad.IsEscorting);
        Assert.All(game.Residents, r => Assert.False(r.IsEscort));
        Assert.Equal(CaravanProblem.None, game.CheckCaravan(second, Plan(village, escort: squad.Id)));
    }

    [Fact]
    public void NewSoldiersDoNotJoinASquadThatIsAway()
    {
        (GameState game, Structure post, Neighbor village) = Start(soldiers: 2, year: 1);
        Squad squad = game.Squads[0];
        game.SendCaravan(post, Plan(village, escort: squad.Id));
        Structure barracks = game.Map.Structures.First(s => s.Kind == StructureKind.Barracks);
        Assert.Equal(RecruitProblem.None, game.Recruit(barracks, SoldierKind.Archer));
        Resident recruit = game.Residents.Single(r => r.Soldier != SoldierKind.None && !r.IsTrainedSoldier);
        recruit.Training = Barracks.TrainingTicks;
        Barracks.Update(game);
        Assert.NotEqual(squad.Id, recruit.SquadId);
        Assert.Equal(2, game.GetMembers(squad).Count());
    }

    [Fact]
    public void EveryAmbushComesToAnEnd()
    {
        Parallel.For(0, 24, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i =>
        {
            int soldiers = i % 3 * 2;
            (GameState game, Structure post, Neighbor village) = Start(soldiers, year: 2 + i % 4 * 2, seed: 100 + i);
            (Caravan caravan, _) = SendIntoAmbush(game, post, Plan(village, escort: soldiers == 0 ? 0 : game.Squads[0].Id));
            List<News> news = RunUntil(game, () => !caravan.IsUnderAttack);
            Assert.Single(news.OfType<AmbushEnded>());
            RunUntil(game, () => game.Caravans.Count == 0 && game.Bandits.Count == 0);
        });
    }

    [Fact]
    public void StolenGoodsEndUpInTheCamp()
    {
        (GameState game, Structure post, Neighbor village) = Start();
        BanditBehavior.PitchCamp(game);
        BanditCamp camp = game.Camp!;
        int before = camp.Loot[Resource.Wood] + camp.Loot[Resource.Gold], guards = game.Bandits.Count;
        camp.NextRaidTick = long.MaxValue;
        (Caravan caravan, _) = SendIntoAmbush(game, post, Plan(village));
        int lost = Finish(game, caravan).OfType<AmbushEnded>().Single().Lost.Sum(g => g.Amount);
        RunUntil(game, () => game.Bandits.All(b => b.CaravanId == 0));
        Assert.Equal(before + lost, camp.Loot[Resource.Wood] + camp.Loot[Resource.Gold]);
        Assert.InRange(game.Bandits.Count, guards, guards + 3);
        Assert.All(game.Bandits, b => Assert.Equal(BanditState.Guarding, b.State));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    public void SavedAmbushGoesOnExactlyTheSame(int soldiers)
    {
        (GameState game, Structure post, Neighbor village) = Start(soldiers);
        (Caravan caravan, _) = SendIntoAmbush(game, post, Plan(village, escort: soldiers == 0 ? 0 : game.Squads[0].Id));
        for (int part = 0; part < 4; part++)
        {
            GameState copy = SaveSerializer.Deserialize(SaveSerializer.Serialize(game));
            for (int i = 0; i < 60; i++)
            {
                game.Advance();
                copy.Advance();
            }
            Assert.Equal(SaveSerializer.Serialize(game), SaveSerializer.Serialize(copy));
        }
    }

    [Fact]
    public void OlderCaravansAreStillOnTheRoad()
    {
        (GameState game, Structure post, Neighbor village) = Start();
        game.SendCaravan(post, Plan(village));
        RunUntil(game, () => game.Caravans[0].State == CaravanState.Outbound);
        JsonNode save = JsonNode.Parse(SaveSerializer.Serialize(game))!;
        save["Version"] = 15;
        foreach (string field in new[] { "EscortId", "AmbushStep", "AmbushSize", "Stolen" }) save["Village"]!["Caravans"]![0]!.AsObject().Remove(field);
        foreach (JsonNode? resident in save["Village"]!["Residents"]!.AsArray()) resident!.AsObject().Remove("IsEscort");
        foreach (JsonNode? neighbor in save["Village"]!["Neighbors"]!.AsArray()) neighbor!.AsObject().Remove("LastRaidTick");
        GameState copy = SaveSerializer.Deserialize(save.ToJsonString());
        Assert.Equal(2, copy.Residents.Count(r => r.IsTravelling));
        RunUntil(copy, () => copy.Caravans.Count == 0);
    }

    [Theory]
    [InlineData("AmbushStep", 99999)]
    [InlineData("AmbushSize", -1)]
    [InlineData("EscortId", -1)]
    public void BrokenAmbushesAreRejected(string field, int value)
    {
        (GameState game, Structure post, Neighbor village) = Start();
        game.SendCaravan(post, Plan(village));
        JsonNode save = JsonNode.Parse(SaveSerializer.Serialize(game))!;
        save["Village"]!["Caravans"]![0]![field] = value;
        Assert.Throws<SaveFormatException>(() => SaveSerializer.Deserialize(save.ToJsonString()));
    }

    [Fact]
    public void WeaponsProtectANeighbor()
    {
        (GameState game, _, Neighbor village) = Start();
        village.Residents = Math.Min(30, village.HouseCount * Neighbor.ResidentsPerHouse);
        village.Stock[Resource.Swords] = village.Stock[Resource.Bows] = 0;
        village.Stock[Resource.Gold] = 100;
        double unarmed = NeighborRaids.GetDefense(village);
        village.Stock[Resource.Swords] = 50;
        double armed = NeighborRaids.GetDefense(village);
        Assert.True(armed > 3 * unarmed);

        NeighborRaids.Raid(game, village, (int)armed);
        Assert.True(game.TakeNews().OfType<NeighborRaided>().Single().WasRepelled);
        Assert.Equal((100, game.Date.Tick), (village.Stock[Resource.Gold], village.LastRaidTick));

        village.Stock[Resource.Swords] = 0;
        int residents = village.Residents;
        float mood = village.Mood;
        NeighborRaids.Raid(game, village, (int)armed);
        NeighborRaided raid = game.TakeNews().OfType<NeighborRaided>().Single();
        Assert.False(raid.WasRepelled);
        Assert.Equal(residents - raid.Dead, village.Residents);
        Assert.InRange(raid.Dead, 1, 5);
        Assert.Equal(60, village.Stock[Resource.Gold]);
        Assert.True(village.Mood < mood);
    }

    [Fact]
    public void NeighborsAreRaidedFromTheSecondYearButNotInWinter()
    {
        var raids = new List<GameDate>();
        for (int seed = 1; seed <= 4; seed++)
        {
            GameState game = GameState.NewGame(seed);
            for (int day = 0; day < 4 * GameDate.DaysPerYear; day++)
            {
                game.Stock[Resource.Bread] = game.Stock[Resource.Coal] = 500;
                for (int i = 0; i < GameDate.TicksPerDay; i++) game.Advance();
                if (game.TakeNews().Any(n => n is NeighborRaided)) raids.Add(game.Date);
            }
        }
        Assert.InRange(raids.Count, 4, 40);
        Assert.All(raids, r => Assert.True(r.Year >= 2));
        Assert.All(raids, r => Assert.NotEqual(Season.Winter, r.Season));
    }
}
