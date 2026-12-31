using Crownless.Simulation.Economy;
using Crownless.Simulation.People;
using Crownless.Simulation.Saving;
using Crownless.Simulation.Time;
using Crownless.Simulation.World;
using Xunit;
using Xunit.Abstractions;

namespace Crownless.Simulation.Tests;

public class EconomyTests(ITestOutputHelper output)
{
    [Theory]
    [InlineData(42)]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(1337)]
    [InlineData(99)]
    public void GoodPlayerSurvivesThreeYears(int seed)
    {
        GameState game = GameState.NewGame(seed);
        var player = new Player(game, Player.GoodPlan) { Pays = true };
        for (int season = 1; season <= 12; season++)
        {
            player.Play(GameDate.TicksPerSeason);
            string stock = string.Join(", ", Enum.GetValues<Resource>().Select(r => $"{r} {game.Stock[r]}"));
            string needs = string.Join(" | ", game.Residents.Select(r => $"{r.Satiety:F0}/{r.Warmth:F0}/{r.Health:F0}/{r.Contentment:F0}"));
            string deaths = string.Join(", ", game.TakeNews().OfType<ResidentDied>().Select(n => n.Cause));
            output.WriteLine($"Seed {seed}, after season {season}: {stock}; {needs}; {deaths}");
        }
        // Four people cannot fend off a band, but they can pay. That does not fully protect against wolves.
        Assert.InRange(game.Residents.Count(r => !r.IsChild), 3, 4);
        Assert.NotNull(game.Leader);
    }

    [Fact]
    public void VillageWithoutPlayerDoesNotSurviveTheFirstYear()
    {
        GameState game = GameState.NewGame(42);
        Advance(game, GameDate.TicksPerYear);
        Assert.Empty(game.Residents);
    }

    [Fact]
    public void BuildingCostsWoodAndGetsFinished()
    {
        GameState game = NewGame();
        int wood = game.Stock[Resource.Wood], housing = game.Housing;
        Structure hut = Player.Build(game, StructureKind.Hut);
        Assert.Equal(wood - hut.Info.WoodCost, game.Stock[Resource.Wood]);
        Assert.False(hut.IsBuilt);
        Assert.Equal(housing, game.Housing);

        Advance(game, GameDate.TicksPerDay * 3);
        Assert.True(hut.IsBuilt);
        Assert.Equal(housing + 4, game.Housing);
    }

    [Fact]
    public void RejectsBadBuildingSites()
    {
        GameState game = NewGame();
        TilePos start = game.Map.Start;
        TilePos water = FindTile(game, (x, y) => game.Map.GetTerrain(x, y) == Terrain.DeepWater);
        TilePos tree = FindTile(game, game.Map.HasTree);
        game.Stock[Resource.Wood] = 100;

        Assert.Equal(PlacementResult.Blocked, game.TryBuild(StructureKind.Hut, water));
        Assert.Equal(PlacementResult.Blocked, game.TryBuild(StructureKind.Hut, tree));
        Assert.Equal(PlacementResult.Blocked, game.TryBuild(StructureKind.Hut, new(-1, 0)));
        Assert.Equal(PlacementResult.Blocked, game.TryBuild(StructureKind.Hut, new(63, 63)));
        Assert.Equal(PlacementResult.Blocked, game.TryBuild(StructureKind.Hut, game.Map.Structures[0].Position));
        Assert.Equal(PlacementResult.Blocked, game.TryBuild(StructureKind.LeaderHouse, new(start.X + 3, start.Y + 2)));
        // Right in front of the door of the first hut.
        Assert.Equal(PlacementResult.Unreachable, game.TryBuild(StructureKind.Hut, new(start.X - 8, start.Y)));

        Assert.Equal(PlacementResult.Ok, game.CheckPlacement(StructureKind.Hut, new(start.X + 3, start.Y + 2)));
        game.Stock[Resource.Wood] = 9;
        Assert.Equal(PlacementResult.NotEnoughWood, game.TryBuild(StructureKind.Hut, new(start.X + 3, start.Y + 2)));
        Assert.Equal(9, game.Stock[Resource.Wood]);
        Assert.Equal(5, game.Map.Structures.Count);
    }

    [Fact]
    public void BuildingMovesPeopleOutOfTheWay()
    {
        GameState game = NewGame();
        game.Stock[Resource.Wood] = 100;
        TilePos position = game.Residents[0].Tile;
        Assert.Equal(PlacementResult.Ok, game.TryBuild(StructureKind.Hut, position));
        Assert.All(game.Residents, r => Assert.True(game.Map.IsWalkable(r.Tile) && r.Path.All(game.Map.IsWalkable)));
    }

    [Fact]
    public void FarmSowsInSpringAndHarvestsInAutumn()
    {
        GameState game = NewGame();
        game.Stock[Resource.Bread] = 1000;
        Structure farm = Player.BuildFinished(game, StructureKind.Farmhouse);
        Assert.Equal(12, farm.FieldTiles.Count);
        Assert.All(farm.FieldTiles, t => Assert.Equal(Terrain.Field, game.Map.GetTerrain(t.X, t.Y)));

        Advance(game, GameDate.TicksPerSeason - 1);
        Assert.All(farm.Fields, f => Assert.Equal(FieldState.Sown, f));
        Advance(game, GameDate.TicksPerSeason);
        Assert.All(farm.Fields, f => Assert.Equal(FieldState.Sown, f));
        Advance(game, 1);
        Assert.All(farm.Fields, f => Assert.Equal(FieldState.Ripe, f));
        Advance(game, GameDate.TicksPerSeason);
        Assert.All(farm.Fields, f => Assert.Equal(FieldState.Fallow, f));
        Assert.Equal(12 * 10, game.Stock[Resource.Grain]);
    }

    [Theory]
    [InlineData(StructureKind.CharcoalKiln, Resource.Wood, Resource.Coal)]
    [InlineData(StructureKind.Bakery, Resource.Grain, Resource.Bread)]
    public void WorkshopsTurnTwoInputsIntoFourOutputs(StructureKind kind, Resource input, Resource result)
    {
        GameState game = NewGame();
        Player.BuildFinished(game, kind);
        game.Stock[Resource.Wood] = 0;
        game.Stock[Resource.Bread] = 0;
        game.Stock[Resource.Meat] = 1000;
        game.Stock[input] = 50;
        Advance(game, GameDate.TicksPerSeason);

        int carried = game.Residents.Sum(r => r.Carrying is { } g ? (g.Resource == input ? g.Amount * 2 : g.Amount) : 0);
        int used = 50 - game.Stock[input];
        Assert.True(used >= 20, $"Only {used} processed.");
        Assert.Equal(used * 2, game.Stock[result] + carried);
    }

    [Fact]
    public void WoodcutterFellsTreesAndHunterBringsMeat()
    {
        GameState game = GameState.NewGame(42);
        Player.BuildFinished(game, StructureKind.Woodcutter);
        Player.BuildFinished(game, StructureKind.HunterLodge);
        int wood = game.Stock[Resource.Wood];
        Advance(game, GameDate.TicksPerDay * 5);
        Assert.True(game.Stock[Resource.Wood] >= wood + 12, $"Wood {game.Stock[Resource.Wood]}");
        Assert.True(game.Stock[Resource.Meat] > 0);
    }

    [Fact]
    public void ForestsGrowBackButNeverTooDense()
    {
        GameState game = GameState.NewGame(42);
        List<TilePos> forest = (from y in Enumerable.Range(0, game.Map.Height) from x in Enumerable.Range(0, game.Map.Width) select new TilePos(x, y))
            .Where(t => game.Map.GetTerrain(t.X, t.Y) == Terrain.ForestFloor).ToList();
        double GetShare() => forest.Count(t => game.Map.HasTree(t.X, t.Y)) / (double)forest.Count;
        double natural = GetShare();
        foreach (TilePos tile in forest) game.Map.SetTree(tile.X, tile.Y, false);
        Advance(game, 3 * GameDate.TicksPerYear);
        Assert.InRange(GetShare(), 0.15, 0.35);
        Advance(game, 12 * GameDate.TicksPerYear);
        Assert.InRange(GetShare(), 0.45, 0.7);
        Assert.InRange(natural, 0.4, 0.7);
    }

    [Fact]
    public void WoodcutterKnowsHowManyTreesAreLeft()
    {
        GameState game = GameState.NewGame(42);
        Structure hut = Player.BuildFinished(game, StructureKind.Woodcutter);
        int trees = game.CountTrees(hut);
        Assert.True(trees > 40);
        TilePos tree = (from y in Enumerable.Range(-20, 40) from x in Enumerable.Range(-20, 40) select new TilePos(hut.Position.X + x, hut.Position.Y + y))
            .First(t => game.Map.HasTree(t.X, t.Y) && game.IsOnMainland(t));
        game.Map.SetTree(tree.X, tree.Y, false);
        Assert.Equal(trees - 1, game.CountTrees(hut));
    }

    [Fact]
    public void FireNeedsCoalOnlyInWinter()
    {
        GameState game = NewGame();
        game.Stock[Resource.Bread] = 1000;
        Advance(game, GameDate.TicksPerSeason * 3 - 1);
        Assert.True(game.FireBurns);
        Advance(game, 1);
        Assert.False(game.FireBurns);

        game.Stock[Resource.Coal] = 10;
        Advance(game, 1);
        Assert.True(game.FireBurns);
        Assert.Equal(9, game.Stock[Resource.Coal]);
        Advance(game, 750);
        Assert.False(game.FireBurns);
    }

    [Fact]
    public void PriorityDecidesWhoGetsWorkers()
    {
        GameState game = GameState.NewGame(42);
        Structure cutter = Player.BuildFinished(game, StructureKind.Woodcutter);
        Structure lodge = Player.BuildFinished(game, StructureKind.HunterLodge);
        game.Stock[Resource.Bread] = 0;

        game.SetPriority(cutter, WorkPriority.Off);
        Assert.Equal((0, 1), (Workers(cutter), Workers(lodge)));
        game.SetPriority(cutter, WorkPriority.High);
        Assert.Equal((2, 1), (Workers(cutter), Workers(lodge)));
        Assert.Null(game.Residents.Single(r => r.IsLeader).EmployerId);

        int Workers(Structure s) => game.Residents.Count(r => r.EmployerId == s.Id);
    }

    [Fact]
    public void DemolishingRefundsHalfButKeepsTheLastStorage()
    {
        GameState game = NewGame();
        Structure farm = Player.BuildFinished(game, StructureKind.Farmhouse);
        Advance(game, 100);
        int wood = game.Stock[Resource.Wood];
        Assert.True(game.TryDemolish(farm));
        Assert.Equal(wood + 7, game.Stock[Resource.Wood]);
        Assert.All(farm.FieldTiles, t => Assert.Equal(Terrain.Grass, game.Map.GetTerrain(t.X, t.Y)));
        Assert.All(game.Residents, r => Assert.NotEqual(farm.Id, r.EmployerId));

        Assert.False(game.TryDemolish(game.Map.Structures.Single(s => s.Kind == StructureKind.Storage)));
        Assert.False(game.TryDemolish(game.Map.Structures.Single(s => s.Kind == StructureKind.Campfire)));
    }

    /// <summary>Builds, demolishes and changes settings at random. This must never lead to an invalid state.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void RandomPlayNeverBreaksTheWorld(int seed)
    {
        GameState game = GameState.NewGame(WorldGenerator.Generate(seed, 64, 64));
        var random = new Random(seed);
        StructureKind[] kinds = Enum.GetValues<StructureKind>();
        int built = 0, demolished = 0;
        for (int i = 0; i < GameDate.TicksPerYear; i++)
        {
            if (i % 40 == 0)
            {
                game.Stock[Resource.Wood] += 5;
                game.Stock[Resource.Stone] += 2;
                game.Stock[Resource.Meat] += 1;
                Structure any = game.Map.Structures[random.Next(game.Map.Structures.Count)];
                var tile = new TilePos(game.Map.Start.X + random.Next(-14, 15), game.Map.Start.Y + random.Next(-10, 11));
                if (random.Next(4) == 0 && game.TryDemolish(any)) demolished++;
                else if (game.TryBuild(kinds[random.Next(kinds.Length)], tile) == PlacementResult.Ok) built++;
                if (game.Map.Structures.Contains(any)) game.SetPriority(any, (WorkPriority)random.Next(4));
            }
            game.Advance();
            Assert.All(game.Residents, r => Assert.True(game.Map.IsWalkable(r.Tile) && r.Path.All(game.Map.IsWalkable)));
            if (i % 400 != 0) continue;

            foreach (Structure s in game.Map.Structures)
            {
                Assert.All(game.Residents, r => Assert.NotNull(game.Pathfinder.FindPath(r.Tile, s.AccessTiles.ToList())));
            }
            string saved = SaveSerializer.Serialize(game);
            Assert.Equal(saved, SaveSerializer.Serialize(SaveSerializer.Deserialize(saved)));
        }
        output.WriteLine($"{built} built, {demolished} demolished, {game.Residents.Count} alive");
        Assert.True(built > 20 && demolished > 5);
    }

    private static GameState NewGame() => GameState.NewGame(WorldGenerator.Generate(42, 64, 64));

    private static void Advance(GameState game, int ticks)
    {
        for (int i = 0; i < ticks; i++) game.Advance();
    }

    private static TilePos FindTile(GameState game, Func<int, int, bool> matches) =>
        Enumerable.Range(0, game.Map.Width * game.Map.Height)
            .Select(i => new TilePos(i % game.Map.Width, i / game.Map.Width))
            .First(t => matches(t.X, t.Y));

    [Fact]
    public void HuntingEmptiesTheForestAndItRecovers()
    {
        GameState game = GameState.NewGame(42);
        Wildlife wildlife = game.Wildlife;
        TilePos tile = game.Map.Start;
        int region = wildlife.RegionOf(tile);
        int animals = 0;
        while (wildlife.TryTake(tile)) animals++;
        Assert.Equal((int)wildlife.GetCapacity(region), animals);
        Assert.InRange(animals, 2, Wildlife.RegionSize * Wildlife.RegionSize / 32);
        Assert.InRange(wildlife.CountAnimals(region), 0, 1);

        wildlife.StartDay();
        Assert.True(wildlife.Shares[region] < 0.5f);
        for (int i = 0; i < Wildlife.DaysToRecover; i++) wildlife.StartDay();
        Assert.Equal(1f, wildlife.Shares[region]);
    }

    [Fact]
    public void HuntersStopWhereNoGameIsLeft()
    {
        GameState game = GameState.NewGame(42);
        Structure lodge = Player.BuildFinished(game, StructureKind.HunterLodge);
        (float share, int feeds) = game.GetWildlife(lodge);
        Assert.Equal(1f, share);
        Assert.InRange(feeds, 5, 100);

        Array.Clear(game.Wildlife.Shares);
        Assert.Equal(0f, game.GetWildlife(lodge).Share);
        int meat = game.Stock[Resource.Meat];
        // Until the next morning, when something grows back.
        for (int i = 0; i < GameDate.TicksPerDay - 1; i++)
        {
            game.Advance();
            Assert.DoesNotContain(game.Residents, r => r.Task.Kind == TaskKind.Hunt);
        }
        Assert.InRange(game.Stock[Resource.Meat], 0, meat);
    }
}
