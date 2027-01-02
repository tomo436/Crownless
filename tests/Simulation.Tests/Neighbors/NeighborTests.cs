using System.Text.Json.Nodes;
using Crownless.Simulation.Combat;
using Crownless.Simulation.Economy;
using Crownless.Simulation.Neighbors;
using Crownless.Simulation.People;
using Crownless.Simulation.Recruiting;
using Crownless.Simulation.Saving;
using Crownless.Simulation.Time;
using Crownless.Simulation.World;
using Xunit;

namespace Crownless.Simulation.Tests;

public class NeighborTests
{
    private static double DistanceToStart(GameState game, Neighbor n) =>
        Math.Sqrt(Math.Pow(n.Center.X - game.Map.Start.X, 2) + Math.Pow(n.Center.Y - game.Map.Start.Y, 2));

    private static void PassDays(GameState game, int days)
    {
        for (int i = 0; i < days * GameDate.TicksPerDay; i++) game.Advance();
    }

    /// <summary>A new world that starts in this season right away.</summary>
    private static GameState AtSeason(int seed, Season season) =>
        SaveSerializer.Deserialize(SetTick(SaveSerializer.Serialize(GameState.NewGame(seed)), (long)season * GameDate.TicksPerSeason));

    private static string SetTick(string text, long tick)
    {
        JsonNode save = JsonNode.Parse(text)!;
        save["Tick"] = tick;
        foreach (JsonNode? stranger in save["Village"]!["Strangers"]!.AsArray()) stranger!["LeavesTick"] = tick + GameDate.TicksPerDay;
        return save.ToJsonString();
    }

    private static void Empty(Neighbor neighbor)
    {
        foreach (Resource resource in Enum.GetValues<Resource>()) neighbor.Stock[resource] = 0;
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(42)]
    [InlineData(1234)]
    public void EveryBiomeHasAReachableVillage(int seed)
    {
        GameState game = GameState.NewGame(seed);

        Assert.InRange(game.Neighbors.Count, 5, 7);
        Assert.Equal(Enum.GetValues<Biome>().Order(), game.Neighbors.Select(n => n.Biome).Distinct().Order());
        Assert.Equal(game.Neighbors.Count, game.Neighbors.Select(n => n.Name).Distinct().Count());
        Assert.InRange(game.Neighbors.Min(n => DistanceToStart(game, n)), 85, 130);
        foreach (Neighbor neighbor in game.Neighbors)
        {
            Assert.Equal(neighbor.Biome, game.Map.GetBiome(neighbor.Center));
            Assert.InRange(neighbor.Residents, 10, 60);
            Assert.True(neighbor.Residents <= neighbor.HouseCount * Neighbor.ResidentsPerHouse);
            Assert.All(neighbor.Houses.Prepend(neighbor.Center).SelectMany(WorldMap.GetArea), t => Assert.False(game.Map.IsWalkable(t)));
            Assert.Contains(neighbor.Square, t => game.Map.IsWalkable(t) && game.Pathfinder.FindPath(game.Leader!.Tile, [t]) is not null);
        }
    }

    [Fact]
    public void SameSeedGivesSameHistory()
    {
        GameState a = GameState.NewGame(5), b = GameState.NewGame(5);
        PassDays(a, 12);
        PassDays(b, 12);
        Assert.Equal(SaveSerializer.Serialize(a), SaveSerializer.Serialize(b));
    }

    [Fact]
    public void VillagesChangeWithoutThePlayer()
    {
        GameState game = GameState.NewGame(3);
        Dictionary<int, int> before = game.Neighbors.ToDictionary(n => n.Id, n => n.Residents);
        PassDays(game, 5 * GameDate.DaysPerYear);

        Assert.True(game.Neighbors.Count(n => Math.Abs(n.Residents - before[n.Id]) >= 3) >= game.Neighbors.Count / 2);
        Assert.Contains(game.Neighbors, n => n.Residents > before[n.Id]);
        Assert.All(game.Neighbors, n => Assert.InRange(n.Residents, 0, Neighbor.MaxResidents));
        Assert.All(game.Neighbors, n => Assert.All(Enum.GetValues<Resource>(), r => Assert.True(n.Stock[r] >= 0)));
    }

    [Fact]
    public void NewHousesStandOnTheMap()
    {
        GameState game = GameState.NewGame(42);
        Neighbor neighbor = game.Neighbors.First(n => n.Biome == Biome.Grassland);
        int houses = neighbor.HouseCount;
        neighbor.Residents = houses * Neighbor.ResidentsPerHouse;
        for (int day = 0; day < 30 && neighbor.HouseCount == houses; day++)
        {
            neighbor.Mood = 100;
            neighbor.Stock[Resource.Bread] = 2000;
            neighbor.Stock[Resource.Wood] = 200;
            NeighborBehavior.StartDay(game);
        }

        Assert.True(neighbor.HouseCount > houses);
        Assert.All(WorldMap.GetArea(neighbor.Houses.Last()), t => Assert.False(game.Map.IsWalkable(t)));
    }

    [Fact]
    public void HungerDrivesPeopleAwayAndSomeComeToThePlayer()
    {
        GameState game = AtSeason(42, Season.Summer);
        // Alone and without supplies, so that nobody can help out.
        foreach (Neighbor n in game.Neighbors) Empty(n);
        Neighbor hungry = game.Neighbors.First(n => n.Biome == Biome.Desert);
        hungry.HouseCount = 8;
        hungry.Residents = 40;
        for (int day = 0; day < 25; day++) NeighborBehavior.StartDay(game);

        Assert.True(hungry.Residents < 35);
        Assert.Contains(game.TakeNews(), n => n is NeighborStarves);
        Assert.Contains(game.Strangers, s => s.Kind == StrangerKind.Refugee && game.Neighbors.Any(n => n.Name == s.Origin));
        Assert.True(game.Strangers.Count <= StrangerBehavior.MaxStrangers);
    }

    [Fact]
    public void RefugeesTakeThePlaceOfOtherStrangers()
    {
        GameState game = AtSeason(42, Season.Summer);
        Assert.True(StrangerBehavior.TryArriveFrom(game, game.Neighbors[0]));
        Assert.Equal(1, game.ArrivalsReplaced);
        int strangers = game.Strangers.Count;
        for (int day = 0; day < 100 && game.ArrivalsReplaced > 0; day++) StrangerBehavior.StartDay(game);

        Assert.Equal(0, game.ArrivalsReplaced);
        Assert.Equal(strangers, game.Strangers.Count);
    }

    [Fact]
    public void HuntingFeedsASmallVillageThroughTheYear()
    {
        GameState game = AtSeason(42, Season.Winter);
        Neighbor village = game.Neighbors.First(n => n.Biome == Biome.Desert);
        Empty(village);
        village.Residents = 6;
        village.Stock[Resource.Coal] = 50;
        for (int day = 0; day < GameDate.DaysPerSeason; day++) NeighborBehavior.StartDay(game);
        Assert.InRange(village.Residents, 6, 8);
    }

    [Fact]
    public void TheLastSurvivorsGiveUpTheirVillageForGood()
    {
        GameState game = AtSeason(42, Season.Winter);
        foreach (Neighbor n in game.Neighbors) Empty(n);
        Neighbor last = game.Neighbors.First(n => n.Biome == Biome.Desert);
        // About this few are left after a raid.
        last.Residents = 5;
        NeighborBehavior.StartDay(game);

        Assert.True(last.IsAbandoned);
        Assert.Contains(game.TakeNews(), n => n is NeighborAbandoned a && a.Village == last.Name);
        Assert.Equal(0, last.InhabitedHouses);
        Assert.True(last.HouseCount > 0);
        for (int day = 0; day < 10; day++) NeighborBehavior.StartDay(game);
        Assert.Equal(0, last.Residents);
    }

    [Fact]
    public void VillagesTradeWithEachOther()
    {
        GameState game = AtSeason(42, Season.Summer);
        foreach (Neighbor n in game.Neighbors) Empty(n);
        Neighbor buyer = game.Neighbors.First(n => n.Biome == Biome.Desert), seller = game.Neighbors.First(n => n.Biome == Biome.Grassland);
        buyer.Stock[Resource.Gold] = 200;
        seller.Stock[Resource.Bread] = 1000;
        for (int i = 0; i < 20 && buyer.Stock[Resource.Bread] == 0; i++) NeighborTrade.StartDay(game);

        Assert.True(buyer.Stock[Resource.Bread] > 0);
        Assert.True(buyer.Stock[Resource.Gold] < 200);
        // Gold and goods only change hands.
        Assert.Equal(200, game.Neighbors.Sum(n => n.Stock[Resource.Gold]));
        Assert.Equal(1000, game.Neighbors.Sum(n => n.Stock[Resource.Bread]));
    }

    [Fact]
    public void RichVillagesBuyAndUseMoreGoods()
    {
        GameState game = GameState.NewGame(42);
        Neighbor poor = game.Neighbors[0], rich = game.Neighbors[1];
        foreach (Neighbor village in new[] { poor, rich })
        {
            village.Residents = 20;
            village.Stock[Resource.Clothes] = 100;
        }
        poor.Stock[Resource.Gold] = 20;
        rich.Stock[Resource.Gold] = 500;
        var winter = new GameDate(3 * GameDate.TicksPerSeason);
        for (int day = 0; day < GameDate.DaysPerSeason; day++)
        {
            NeighborEconomy.Consume(poor, winter, game.Random);
            NeighborEconomy.Consume(rich, winter, game.Random);
        }
        Assert.InRange(100 - poor.Stock[Resource.Clothes], 6, 14);
        Assert.InRange(100 - rich.Stock[Resource.Clothes], 22, 38);
    }

    [Fact]
    public void NobodySellsFoodTheyNeedThemselves()
    {
        GameState game = AtSeason(42, Season.Summer);
        foreach (Neighbor n in game.Neighbors)
        {
            Empty(n);
            n.Stock[Resource.Gold] = 500;
        }
        Neighbor seller = game.Neighbors.First(n => n.Biome == Biome.Grassland);
        seller.Stock[Resource.Bread] = (int)(5 * NeighborEconomy.MealsPerDay(seller));
        int bread = seller.Stock[Resource.Bread];
        for (int i = 0; i < 20; i++) NeighborTrade.StartDay(game);
        Assert.Equal(bread, seller.Stock[Resource.Bread]);
    }

    [Fact]
    public void LeaderLearnsPricesByVisiting()
    {
        GameState game = GameState.NewGame(42);
        Neighbor nearest = game.Neighbors.MinBy(n => DistanceToStart(game, n))!;
        Assert.Null(nearest.LastVisit);
        Assert.Equal(OrderResult.Ok, game.Visit(nearest));
        for (int i = 0; i < 8 * GameDate.TicksPerDay && nearest.LastVisit is null; i++) game.Advance();

        Assert.NotNull(nearest.LastVisit);
        Assert.Contains(game.TakeNews(), n => n is NeighborVisited { IsFirst: true });
        Assert.All(game.Neighbors.Where(n => n != nearest), n => Assert.Null(n.LastVisit));
        // The prices stay as they were on the visit.
        int seen = nearest.LastVisit!.Stock[Resource.Wood];
        nearest.Stock[Resource.Wood] += 500;
        Assert.Equal(seen, nearest.LastVisit.Stock[Resource.Wood]);
        Assert.True(Neighbor.GetPurchase(nearest.LastVisit, Resource.Wood, 50).Price > 0);
    }

    [Fact]
    public void ScarceGoodsCostMoreThanPlentifulOnes()
    {
        var few = new Visit(0, 30, new Stock());
        var many = new Visit(0, 30, new Stock());
        few.Stock[Resource.Bread] = 20;
        many.Stock[Resource.Bread] = 900;
        Assert.True(Neighbor.GetSale(few, Resource.Bread, 50).Price > Neighbor.GetSale(many, Resource.Bread, 50).Price);
        Assert.True(Neighbor.GetPurchase(few, Resource.Bread, 50).Price > Neighbor.GetPurchase(many, Resource.Bread, 50).Price);
    }

    [Fact]
    public void PlayerCannotBuildInAVillage()
    {
        GameState game = GameState.NewGame(42);
        game.Stock[Resource.Wood] = 500;
        Neighbor neighbor = game.Neighbors[0];
        TilePos free = Enumerable.Range(-10, 20).SelectMany(y => Enumerable.Range(-10, 20).Select(x => new TilePos(neighbor.Center.X + x, neighbor.Center.Y + y)))
            .First(t => WorldMap.GetArea(t).All(game.Map.IsWalkable) && WorldMap.GetArea(t).All(a => game.Map.GetDeposit(a) == Deposit.None && !game.Map.HasTree(a.X, a.Y)));
        Assert.Equal(PlacementResult.ForeignLand, game.CheckPlacement(StructureKind.Hut, free));
    }

    [Fact]
    public void SaveKeepsNeighbors()
    {
        GameState game = GameState.NewGame(42);
        PassDays(game, 3);
        Neighbor visited = game.Neighbors[1];
        visited.LastVisit = new Visit(game.Date.Tick, visited.Residents, new Stock());
        visited.LastVisit.Stock[Resource.Iron] = 7;
        string text = SaveSerializer.Serialize(game);
        GameState loaded = SaveSerializer.Deserialize(text);

        Assert.Equal(text, SaveSerializer.Serialize(loaded));
        Assert.Equal(7, loaded.Neighbors[1].LastVisit!.Stock[Resource.Iron]);
        PassDays(game, 2);
        PassDays(loaded, 2);
        Assert.Equal(SaveSerializer.Serialize(game), SaveSerializer.Serialize(loaded));
    }

    [Theory]
    [InlineData(256, 2)]
    [InlineData(512, 7)]
    public void OldSavesGetNeighborsAwayFromThePlayer(int size, int most)
    {
        JsonNode save = JsonNode.Parse(SaveSerializer.Serialize(GameState.NewGame(WorldGenerator.Generate(42, size, size))))!;
        save["Version"] = 13;
        save["Village"]!.AsObject().Remove("Neighbors");
        GameState game = SaveSerializer.Deserialize(save.ToJsonString());

        Assert.InRange(game.Neighbors.Count, 1, most);
        Assert.All(game.Neighbors, n => Assert.All(game.Map.Structures, s => Assert.True(n.DistanceTo(s.Position) > Neighbor.Radius)));
        Assert.All(game.People, p => Assert.True(game.Map.IsWalkable(p.Tile)));
    }

    [Theory]
    [InlineData("Residents", 999)]
    [InlineData("Id", 0)]
    [InlineData("Biome", 9)]
    [InlineData("HouseCount", 99)]
    [InlineData("X", -4)]
    public void RejectsBrokenNeighbors(string field, int value)
    {
        JsonNode save = JsonNode.Parse(SaveSerializer.Serialize(GameState.NewGame(42)))!;
        save["Village"]!["Neighbors"]![0]![field] = value;
        Assert.Throws<SaveFormatException>(() => SaveSerializer.Deserialize(save.ToJsonString()));
    }

    [Fact]
    public void BanditsCampAwayFromVillages()
    {
        for (int seed = 1; seed <= 4; seed++)
        {
            GameState game = GameState.NewGame(seed);
            BanditBehavior.PitchCamp(game);
            if (game.Camp is { } camp) Assert.All(game.Neighbors, n => Assert.True(n.DistanceTo(camp.Position) > Neighbor.Radius));
        }
    }
}
