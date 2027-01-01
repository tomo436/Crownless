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

public class CaravanTests
{
    private const int EnoughDays = 20;

    private static (GameState Game, Structure Post, Neighbor Village) Start(int seed = 42)
    {
        GameState game = GameState.NewGame(seed);
        Structure post = Player.BuildFinished(game, StructureKind.TradingPost);
        game.Stock[Resource.Bread] = 200;
        game.Stock[Resource.Wood] = 200;
        game.Stock[Resource.Gold] = 50;
        return (game, post, game.Neighbors.MinBy(n => (game.GetTravelDays(n), n.Id))!);
    }

    private static CaravanPlan Wood(Neighbor village, int amount = 30, int carriers = 1) =>
        new(village.Id, carriers, amount == 0 ? [] : [new Goods(Resource.Wood, amount)], []);

    /// <summary>Simulates until the caravan has this state, and for null until it is back.</summary>
    private static List<News> RunUntil(GameState game, CaravanState? state)
    {
        var news = new List<News>();
        for (int i = 0; i < EnoughDays * GameDate.TicksPerDay; i++)
        {
            if (game.Caravans.FirstOrDefault()?.State == state) return news;
            game.Advance();
            news.AddRange(game.TakeNews());
        }
        throw new InvalidOperationException($"The caravan does not reach {state}.");
    }

    private static int CountAll(GameState game, Resource resource) =>
        game.Stock[resource] + game.Neighbors.Sum(n => n.Stock[resource]) + game.Caravans.Sum(c => c.Cargo[resource] + c.Provisions[resource]);

    private static GameState AtDay(int day)
    {
        JsonNode save = JsonNode.Parse(SaveSerializer.Serialize(Start().Game))!;
        save["Tick"] = (long)day * GameDate.TicksPerDay;
        return SaveSerializer.Deserialize(save.ToJsonString());
    }

    [Fact]
    public void CaravanTradesAndComesBack()
    {
        (GameState game, Structure post, Neighbor village) = Start();
        village.Stock[Resource.Gold] = 200;
        village.Stock[Resource.Wood] = 0;
        village.Stock[Resource.Salt] = 20;
        CaravanPlan plan = new(village.Id, 2, [new Goods(Resource.Wood, 40)], [new Goods(Resource.Salt, 5)], Gold: 40);

        Assert.Equal(CaravanProblem.None, game.SendCaravan(post, plan));
        Assert.Equal(160, game.Stock[Resource.Wood]);
        Assert.Equal(200 - game.CountProvisions(village, 2), game.Stock[Resource.Bread]);
        Assert.Equal(2, game.GetMembers(game.Caravans[0]).Count());

        CaravanTraded trade = RunUntil(game, CaravanState.Resting).OfType<CaravanTraded>().Single();
        Assert.Equal([new Goods(Resource.Wood, 40)], trade.Result.Sold);
        Assert.Equal([new Goods(Resource.Salt, 5)], trade.Result.Bought);
        Assert.True(trade.Result.Earned > 20);
        Assert.Equal(game.Date.Tick, village.LastVisit!.Tick);
        Assert.True(village.Relation > Neighbor.StartingRelation);

        CaravanReturned back = RunUntil(game, null).OfType<CaravanReturned>().Single();
        Assert.Contains(new Goods(Resource.Salt, 5), back.Cargo);
        Assert.Contains(new Goods(Resource.Gold, 40 + trade.Result.Earned - trade.Result.Spent), back.Cargo);
        Assert.All(game.Residents, r => Assert.Equal(0, r.CaravanId));
        Assert.All(game.Residents, r => Assert.False(r.IsTravelling));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(1234)]
    public void EveryVillageIsReachedOnTimeAndEveryoneSurvives(int seed)
    {
        (GameState game, _, _) = Start(seed);
        for (int i = 0; i < 2 * game.Neighbors.Count; i++) game.AddResident(StartingVillage.CreatePerson(game, game.Leader!.Tile));
        var arrivals = new Dictionary<int, double>();
        var members = new List<Resident>();
        foreach (Neighbor village in game.Neighbors)
        {
            Structure post = Player.BuildFinished(game, StructureKind.TradingPost);
            game.Stock[Resource.Bread] = 200;
            Assert.Equal(CaravanProblem.None, game.SendCaravan(post, Wood(village, carriers: 2)));
            members.AddRange(game.GetMembers(game.Caravans[^1]));
        }

        for (int i = 0; i < EnoughDays * GameDate.TicksPerDay && game.Caravans.Count > 0; i++)
        {
            game.Advance();
            foreach (Caravan caravan in game.Caravans.Where(c => c.State == CaravanState.Resting)) arrivals.TryAdd(caravan.Plan.NeighborId, (double)game.Date.Tick / GameDate.TicksPerDay);
        }
        Assert.Empty(game.Caravans);
        // Half a day for loading is added.
        Assert.All(game.Neighbors, n => Assert.InRange(arrivals[n.Id], game.GetTravelDays(n) - 1, game.GetTravelDays(n) + 0.5));
        Assert.All(members, m => Assert.Contains(m, game.Residents));
        Assert.All(members, m => Assert.True(m.Satiety > 0, m.Name));
    }

    [Fact]
    public void TravellersWalkInALine()
    {
        (GameState game, Structure post, Neighbor village) = Start();
        game.SendCaravan(post, Wood(village, carriers: 3));
        RunUntil(game, CaravanState.Outbound);
        for (int i = 0; i < 2 * GameDate.TicksPerDay; i++) game.Advance();

        List<TilePos> tiles = game.GetMembers(game.Caravans[0]).Select(m => m.Tile).ToList();
        Assert.Equal(3, tiles.Distinct().Count());
        Assert.True(Fighting.Distance(tiles[0], tiles[2]) <= 6);
    }

    [Fact]
    public void NothingIsLostOnTheWay()
    {
        (GameState game, Structure post, Neighbor village) = Start();
        int wood = CountAll(game, Resource.Wood), gold = CountAll(game, Resource.Gold);
        game.SendCaravan(post, new CaravanPlan(village.Id, 2, [new Goods(Resource.Wood, 50)], [], Gold: 30));

        Assert.Equal(wood, CountAll(game, Resource.Wood));
        Assert.Equal(gold, CountAll(game, Resource.Gold));
        Assert.True(game.TryCancel(game.Caravans[0]));
        Assert.Equal((200, 50, 200), (game.Stock[Resource.Wood], game.Stock[Resource.Gold], game.Stock[Resource.Bread]));
        Assert.Empty(game.Caravans);
        Assert.All(game.Residents, r => Assert.Equal(0, r.CaravanId));
    }

    [Fact]
    public void OnceOnTheRoadThereIsNoCallingBack()
    {
        (GameState game, Structure post, Neighbor village) = Start();
        game.SendCaravan(post, Wood(village));
        RunUntil(game, CaravanState.Outbound);
        Assert.False(game.TryCancel(game.Caravans[0]));
        Assert.Single(game.Caravans);
    }

    [Fact]
    public void TravellersNeitherWorkNorFight()
    {
        (GameState game, Structure post, Neighbor village) = Start();
        game.SendCaravan(post, Wood(village, carriers: 2));
        List<Resident> members = game.GetMembers(game.Caravans[0]).ToList();
        RunUntil(game, CaravanState.Outbound);
        for (int i = 0; i < 100; i++) game.Advance();

        game.CallMilitia();
        Assert.All(members, m => Assert.Equal((0, null, true), (m.SquadId, m.EmployerId, m.IsTravelling)));
        var wolf = new Animal(AnimalKind.Wolf) { Id = game.NextAnimalId++, Tile = members[0].Tile, Home = members[0].Tile, LeavesTick = long.MaxValue };
        game.AddAnimal(wolf);
        for (int i = 0; i < 100; i++) game.Advance();
        Assert.All(members, m => Assert.Equal(Resident.MaxNeed, m.Health));
    }

    [Fact]
    public void ProblemsAreReported()
    {
        (GameState game, Structure post, Neighbor village) = Start();
        Structure hut = Player.BuildFinished(game, StructureKind.Hut);

        Assert.Equal(CaravanProblem.NotBuilt, game.CheckCaravan(hut, Wood(village)));
        Assert.Equal(CaravanProblem.TooHeavy, game.CheckCaravan(post, Wood(village, 31)));
        Assert.Equal(CaravanProblem.TooHeavy, game.CheckCaravan(post, new CaravanPlan(village.Id, 1, [], [new Goods(Resource.Salt, 31)])));
        Assert.Equal(CaravanProblem.NotEnoughGoods, game.CheckCaravan(post, new CaravanPlan(village.Id, 1, [new Goods(Resource.Swords, 1)], [])));
        Assert.Equal(CaravanProblem.NotEnoughGoods, game.CheckCaravan(post, new CaravanPlan(village.Id, 1, [], [], Gold: 51)));
        Assert.Throws<ArgumentException>(() => game.CheckCaravan(post, Wood(village, -1)));
        Assert.Throws<ArgumentException>(() => game.CheckCaravan(post, Wood(village, carriers: 4)));

        int needed = game.CountProvisions(village, 1);
        game.Stock[Resource.Bread] = needed + 9;
        game.Stock[Resource.Meat] = 0;
        Assert.Equal(CaravanProblem.NotEnoughFood, game.CheckCaravan(post, new CaravanPlan(village.Id, 1, [new Goods(Resource.Bread, 10)], [])));
        Assert.Equal(CaravanProblem.None, game.CheckCaravan(post, new CaravanPlan(village.Id, 1, [new Goods(Resource.Bread, 9)], [])));

        Assert.Equal(CaravanProblem.None, game.SendCaravan(post, Wood(village)));
        Assert.Equal(CaravanProblem.Busy, game.CheckCaravan(post, Wood(village)));

        village.Residents = 0;
        Structure second = Player.BuildFinished(game, StructureKind.TradingPost);
        Assert.Equal(CaravanProblem.Abandoned, game.CheckCaravan(second, Wood(village)));
        foreach (Resident resident in game.Residents) resident.IsWounded = true;
        Assert.Equal(CaravanProblem.NoOne, game.CheckCaravan(second, Wood(game.Neighbors.First(n => !n.IsAbandoned))));
    }

    [Theory]
    [InlineData(28, CaravanProblem.TooLate)]
    [InlineData(32, CaravanProblem.Winter)]
    [InlineData(40, CaravanProblem.None)]
    public void NobodyLeavesForTheWinter(int day, CaravanProblem expected)
    {
        GameState game = AtDay(day);
        Structure post = game.Map.Structures.Single(s => s.Kind == StructureKind.TradingPost);
        Assert.Equal(expected, game.CheckCaravan(post, Wood(game.Neighbors.MinBy(n => game.GetTravelDays(n))!)));
    }

    [Fact]
    public void AbandonedVillageSendsTheCaravanHome()
    {
        (GameState game, Structure post, Neighbor village) = Start();
        game.SendCaravan(post, Wood(village));
        RunUntil(game, CaravanState.Outbound);
        village.Residents = 0;
        List<News> news = RunUntil(game, null);
        Assert.Single(news.OfType<CaravanFoundRuin>());
        Assert.Contains(new Goods(Resource.Wood, 30), news.OfType<CaravanReturned>().Single().Cargo);
    }

    [Fact]
    public void BlockedRoadIsLeftForAnother()
    {
        (GameState game, Structure post, Neighbor village) = Start();
        game.SendCaravan(post, Wood(village, carriers: 2));
        RunUntil(game, CaravanState.Outbound);
        // A house in the middle of the route, once on the way there and still there on the way back.
        IReadOnlyList<TilePos> route = game.Caravans[0].Route;
        TilePos place = route.Skip(20).First(t => { game.Stock[Resource.Wood] = 100; return game.TryBuild(StructureKind.Hut, t) == PlacementResult.Ok; });
        Assert.False(game.Map.IsWalkable(place));
        Assert.Single(RunUntil(game, null).OfType<CaravanReturned>());
    }

    [Fact]
    public void DemolishedPostCancelsOnlyWhileLoading()
    {
        (GameState game, Structure post, Neighbor village) = Start();
        game.SendCaravan(post, Wood(village));
        Assert.True(game.TryDemolish(post));
        game.Advance();
        Assert.Empty(game.Caravans);

        (game, post, village) = Start();
        game.SendCaravan(post, Wood(village));
        RunUntil(game, CaravanState.Outbound);
        Assert.True(game.TryDemolish(post));
        Assert.Single(RunUntil(game, null).OfType<CaravanReturned>());
    }

    [Fact]
    public void LostCaravanIsReported()
    {
        (GameState game, Structure post, Neighbor village) = Start();
        game.SendCaravan(post, Wood(village));
        RunUntil(game, CaravanState.Outbound);
        Resident carrier = game.GetMembers(game.Caravans[0]).Single();
        carrier.Health = 0;
        game.Advance();
        game.Advance();
        Assert.Empty(game.Caravans);
        Assert.Single(game.TakeNews().OfType<CaravanLost>());
    }

    [Fact]
    public void HeirOnTheRoadTakesOverAfterTheReturn()
    {
        (GameState game, Structure post, Neighbor village) = Start();
        game.SendCaravan(post, Wood(village));
        RunUntil(game, CaravanState.Outbound);
        Resident heir = game.GetMembers(game.Caravans[0]).Single();
        game.NameSuccessor(heir);
        game.Leader!.Health = 0;
        game.Advance();
        game.Advance();

        Assert.True(heir.IsLeader);
        Assert.Equal(OrderResult.Travelling, game.SendLeader(game.Map.Start));
        RunUntil(game, null);
        Assert.NotEqual(OrderResult.Travelling, game.SendLeader(game.Map.Start));
    }

    [Fact]
    public void PoorVillagePaysWithItsWares()
    {
        (GameState game, _, Neighbor village) = Start();
        village.Stock[Resource.Gold] = 5;
        village.Stock[Resource.Wood] = 0;
        village.Stock[Resource.Salt] = 30;
        var cargo = new Stock();
        cargo[Resource.Wood] = 60;
        var plan = new CaravanPlan(village.Id, 2, [new Goods(Resource.Wood, 60)], [new Goods(Resource.Salt, 15)]);
        CaravanResult result = CaravanTrade.Exchange(village, plan, cargo, game.Date, 50);

        Assert.True(result.Earned > 30, $"{result.Earned}");
        Assert.True(result.Bought.Single().Amount >= 5);
        Assert.Equal(5 + result.Spent - result.Earned, village.Stock[Resource.Gold]);
    }

    [Fact]
    public void VillagesKeepTheFoodTheyNeed()
    {
        (GameState game, _, Neighbor village) = Start();
        foreach (Resource food in new[] { Resource.Bread, Resource.Meat, Resource.Grain }) village.Stock[food] = 5;
        var cargo = new Stock();
        cargo[Resource.Gold] = 1000;
        var plan = new CaravanPlan(village.Id, 3, [], [new Goods(Resource.Bread, 50)], 1000);
        Assert.Empty(CaravanTrade.Exchange(village, plan, cargo, game.Date, 50).Bought);

        village.Stock[Resource.Bread] = 5000;
        Assert.Equal(50, CaravanTrade.Exchange(village, plan, cargo, game.Date, 50).Bought.Single().Amount);
    }

    [Fact]
    public void PurchasesNeverExceedTheLoad()
    {
        (GameState game, _, Neighbor village) = Start();
        village.Stock[Resource.Gold] = 0;
        village.Stock[Resource.Salt] = 100;
        var cargo = new Stock();
        cargo[Resource.Wood] = 30;
        cargo[Resource.Gold] = 1000;
        var plan = new CaravanPlan(village.Id, 1, [new Goods(Resource.Wood, 30)], [new Goods(Resource.Salt, 30)], 1000);
        CaravanTrade.Exchange(village, plan, cargo, game.Date, 50);
        Assert.InRange(CaravanTrade.CountLoad(cargo), 1, Caravan.LoadPerCarrier);
    }

    [Fact]
    public void GiftsHelpMostInHunger()
    {
        (GameState game, Structure post, Neighbor village) = Start();
        Goods[] bread = [new Goods(Resource.Bread, 30)];
        village.HungryDays = 0;
        float usual = CaravanTrade.GetGiftPoints(village, bread);
        village.HungryDays = 5;
        Assert.True(CaravanTrade.GetGiftPoints(village, bread) >= 2 * usual && usual > 0);
        Assert.InRange(CaravanTrade.GetGiftPoints(village, [new Goods(Resource.Clothes, 90)]), 1, 20);

        village.HungryDays = 0;
        int before = village.Stock[Resource.Gold];
        game.SendCaravan(post, new CaravanPlan(village.Id, 1, bread, [], IsGift: true));
        CaravanTraded trade = RunUntil(game, CaravanState.Resting).OfType<CaravanTraded>().Single();
        Assert.True(trade.IsGift);
        Assert.Equal((0, 0), (trade.Result.Earned, trade.Result.Spent));
        Assert.Equal(bread, trade.Result.Sold);
        Assert.True(village.Relation > Neighbor.StartingRelation);
        Assert.True(before >= 0);
    }

    [Fact]
    public void FriendsMakeBetterPrices()
    {
        (GameState game, _, Neighbor village) = Start();
        NeighborBehavior.Remember(game, village);
        var plan = new CaravanPlan(village.Id, 1, [new Goods(Resource.Clothes, 10)], []);
        village.LastVisit!.Stock[Resource.Gold] = 500;
        int stranger = game.EstimateCaravan(plan)!.Earned;
        village.ChangeRelation(1000);
        Assert.Equal(100, village.Relation);
        Assert.True(game.EstimateCaravan(plan)!.Earned > stranger);
    }

    [Fact]
    public void EstimateNeedsAVisitAndChangesNothing()
    {
        (GameState game, _, Neighbor village) = Start();
        CaravanPlan plan = Wood(village, 30);
        Assert.Null(game.EstimateCaravan(plan));
        NeighborBehavior.Remember(game, village);
        string before = SaveSerializer.Serialize(game);
        CaravanResult estimate = game.EstimateCaravan(plan)!;
        Assert.Equal(before, SaveSerializer.Serialize(game));

        var cargo = new Stock();
        cargo[Resource.Wood] = 30;
        CaravanResult real = CaravanTrade.Exchange(village, plan, cargo, game.Date, game.GetStanding(village));
        Assert.Equal((estimate.Earned, estimate.Spent), (real.Earned, real.Spent));
    }

    [Theory]
    [InlineData(CaravanState.Gathering)]
    [InlineData(CaravanState.Outbound)]
    [InlineData(CaravanState.Resting)]
    [InlineData(CaravanState.Returning)]
    public void SavedCaravanGoesOnExactlyTheSame(CaravanState state)
    {
        (GameState game, Structure post, Neighbor village) = Start();
        village.ChangeRelation(7);
        game.SendCaravan(post, new CaravanPlan(village.Id, 2, [new Goods(Resource.Wood, 40)], [new Goods(Resource.Salt, 5)], 20));
        RunUntil(game, state);
        for (int i = 0; i < 30; i++) game.Advance();
        GameState copy = SaveSerializer.Deserialize(SaveSerializer.Serialize(game));
        for (int i = 0; i < 2 * GameDate.TicksPerDay; i++)
        {
            game.Advance();
            copy.Advance();
        }
        Assert.Equal(SaveSerializer.Serialize(game), SaveSerializer.Serialize(copy));
    }

    [Fact]
    public void OlderSavesStartWithANeutralRelation()
    {
        JsonNode save = JsonNode.Parse(SaveSerializer.Serialize(GameState.NewGame(42)))!;
        save["Version"] = 14;
        save["Village"]!.AsObject().Remove("Caravans");
        foreach (JsonNode? village in save["Village"]!["Neighbors"]!.AsArray()) village!.AsObject().Remove("Relation");
        GameState game = SaveSerializer.Deserialize(save.ToJsonString());
        Assert.Empty(game.Caravans);
        Assert.All(game.Neighbors, n => Assert.Equal(Neighbor.StartingRelation, n.Relation));
    }

    [Theory]
    [InlineData("NeighborId", 99)]
    [InlineData("Carriers", 0)]
    [InlineData("State", 9)]
    [InlineData("Id", 9999)]
    public void BrokenCaravansAreRejected(string field, int value)
    {
        (GameState game, Structure post, Neighbor village) = Start();
        game.SendCaravan(post, Wood(village));
        JsonNode save = JsonNode.Parse(SaveSerializer.Serialize(game))!;
        save["Village"]!["Caravans"]![0]![field] = value;
        Assert.Throws<SaveFormatException>(() => SaveSerializer.Deserialize(save.ToJsonString()));
    }

    /// <summary>The goal of version 0.3: earn gold with your own goods and use it to buy what is not available at home.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(12)]
    [InlineData(42)]
    public void CarefulPlayerLivesFromTrade(int seed)
    {
        // Only trade counts here, without wells and healers that wait for disasters.
        GameState game = GameState.NewGame(seed, hasDisasters: false);
        var player = new Player(game, Player.GrowingPlan) { Expands = true, Recruits = true, MinDaysOfFood = 8, Pays = true, Trades = true, SendsCaravans = true, Prepares = false };
        player.Play(5 * GameDate.TicksPerYear / 2);
        player.News.AddRange(game.TakeNews());
        List<CaravanTraded> trades = player.News.OfType<CaravanTraded>().ToList();
        Assert.True(player.Caravans.Gold >= 40, $"{player.Caravans} gold and journeys");
        Assert.Contains(trades, t => t.Result.Bought.Any(g => g.Resource is Resource.Salt or Resource.Clothes) && t.Result.Earned >= t.Result.Spent);
        Assert.False(game.IsLost);
    }
}
