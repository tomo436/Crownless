using Crownless.Simulation.Economy;
using Crownless.Simulation.People;
using Crownless.Simulation.Saving;
using Crownless.Simulation.Time;
using Crownless.Simulation.World;
using Xunit;

namespace Crownless.Simulation.Tests;

public class MiningTests
{
    public static TheoryData<int> Seeds => [42, 1, 7, 1337, 99, 2, 3, 4];

    [Theory]
    [MemberData(nameof(Seeds))]
    public void StoneAndIronCanBeMinedNearTheStart(int seed)
    {
        GameState game = GameState.NewGame(seed);
        foreach (StructureKind kind in new[] { StructureKind.Quarry, StructureKind.Mine })
        {
            Structure workplace = BuildAtDeposit(game, kind);
            Assert.InRange(workplace.DistanceTo(game.Map.Start), 5, 32);
            Resource product = kind == StructureKind.Mine ? Resource.Iron : Resource.Stone;
            for (int i = 0; i < 1500 && game.Stock[product] == 0; i++) game.Advance();
            Assert.True(game.Stock[product] > 0);
        }
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public void DepositsLieOnFreeGround(int seed)
    {
        GameState game = GameState.NewGame(seed);
        List<TilePos> deposits = Deposits(game.Map).ToList();
        Assert.InRange(deposits.Count, 50, 1500);
        Assert.All(deposits, t =>
        {
            Assert.False(game.Map.HasTree(t.X, t.Y));
            Assert.True(game.Map.GetTerrain(t.X, t.Y).IsFertile());
            Assert.True(game.Map.IsWalkable(t));
        });
    }

    [Fact]
    public void QuarryNeedsRocksNearby()
    {
        GameState game = GameState.NewGame(42);
        game.Stock[Resource.Wood] = 100;
        var nextToFire = new TilePos(game.Map.Start.X + 4, game.Map.Start.Y + 3);
        Assert.Equal(PlacementResult.NoDeposit, game.TryBuild(StructureKind.Quarry, nextToFire));
        Assert.Equal(PlacementResult.NoDeposit, game.TryBuild(StructureKind.Mine, nextToFire));
        TilePos rock = Deposits(game.Map).First();
        Assert.Equal(PlacementResult.Blocked, game.TryBuild(StructureKind.Hut, rock));
        Assert.Equal(100, game.Stock[Resource.Wood]);
    }

    [Fact]
    public void SmithyCostsStoneAndGivesHalfBack()
    {
        GameState game = GameState.NewGame(42);
        game.Stock[Resource.Wood] = 100;
        Assert.Equal(PlacementResult.NotEnoughStone, game.CheckPlacement(StructureKind.Smithy, new(game.Map.Start.X + 4, game.Map.Start.Y + 3)));
        game.Stock[Resource.Stone] = 10;
        Structure smithy = Player.Build(game, StructureKind.Smithy);
        Assert.Equal((85, 0), (game.Stock[Resource.Wood], game.Stock[Resource.Stone]));
        smithy.WorkDone = smithy.Info.BuildWork;
        Assert.Equal((7, 5), game.GetRefund(smithy));
        Assert.True(game.TryDemolish(smithy));
        Assert.Equal((92, 5), (game.Stock[Resource.Wood], game.Stock[Resource.Stone]));
    }

    [Theory]
    [InlineData(Resource.Tools, 7, 7, 3)]
    [InlineData(Resource.Swords, 6, 6, 3)]
    [InlineData(Resource.Bows, 0, 0, 3)]
    public void SmithyMakesTheChosenProduct(Resource product, int iron, int coal, int atLeast)
    {
        GameState game = CreateSmithy(out Structure smithy);
        int winterCoal = Provisions.CoalForWinter(game.Residents.Count);
        game.SetProduct(smithy, product);
        game.Stock[Resource.Iron] = iron;
        game.Stock[Resource.Coal] = winterCoal + coal;
        for (int i = 0; i < 2500; i++) game.Advance();

        int made = game.Stock[product] + game.Residents.Count(r => product == Resource.Tools && r.ToolUses > 0);
        Assert.True(made >= atLeast, $"{made} produced");
        Assert.True(game.Stock[Resource.Coal] >= winterCoal);
    }

    [Fact]
    public void SmithyExplainsWhyItRests()
    {
        GameState game = CreateSmithy(out Structure smithy);
        game.Stock[Resource.Coal] = Provisions.CoalForWinter(4);
        game.Stock[Resource.Iron] = 5;
        Assert.Equal(SmithyProblem.Coal, game.GetSmithyProblem(smithy));
        game.Stock[Resource.Coal] = 200;
        Assert.Equal(SmithyProblem.None, game.GetSmithyProblem(smithy));
        game.Stock[Resource.Iron] = 0;
        Assert.Equal(SmithyProblem.Iron, game.GetSmithyProblem(smithy));
        game.Stock[Resource.Tools] = 4;
        Assert.Equal(SmithyProblem.Full, game.GetSmithyProblem(smithy));
        game.SetProduct(smithy, Resource.Bows);
        game.Stock[Resource.Wood] = 5;
        Assert.Equal(SmithyProblem.Wood, game.GetSmithyProblem(smithy));
        Assert.Throws<ArgumentException>(() => game.SetProduct(smithy, Resource.Bread));
    }

    [Fact]
    public void ToolsSpeedUpWorkAndWearOut()
    {
        GameState game = GameState.NewGame(42);
        game.Stock[Resource.Tools] = 10;
        Player.BuildFinished(game, StructureKind.Woodcutter);
        Player.BuildFinished(game, StructureKind.CharcoalKiln);
        for (int i = 0; i < 1500; i++) game.Advance();

        // Three residents take one each, the leader does not.
        Assert.Equal(7, game.Stock[Resource.Tools]);
        Assert.Equal(0, game.Leader!.ToolUses);
        Resident worker = game.Residents.First(r => r.ToolUses is > 0 and < Work.UsesPerTool);
        worker.Task = new WorkTask(TaskKind.ChopTree);
        int fast = Work.GetDuration(game, worker);
        worker.ToolUses = 0;
        Assert.Equal(fast, Work.GetDuration(game, worker) * 0.75f, 1f);
    }

    [Fact]
    public void ToolsRaiseTheHarvestOfWood()
    {
        Assert.True(WoodAfterASeason(tools: 20) > WoodAfterASeason(tools: 0) * 1.05f);

        static int WoodAfterASeason(int tools)
        {
            GameState game = GameState.NewGame(42);
            game.Stock[Resource.Wood] = 0;
            game.Stock[Resource.Tools] = tools;
            Player.BuildFinished(game, StructureKind.Woodcutter);
            game.Stock[Resource.Wood] = 0;
            for (int i = 0; i < GameDate.TicksPerSeason; i++) game.Advance();
            return game.Stock[Resource.Wood];
        }
    }

    [Fact]
    public void MiningAndSmithySurviveSaving()
    {
        GameState game = CreateSmithy(out Structure smithy);
        BuildAtDeposit(game, StructureKind.Mine);
        game.SetProduct(smithy, Resource.Swords);
        game.Stock[Resource.Coal] = 200;
        game.Stock[Resource.Tools] = 5;
        for (int i = 0; i < 2000; i++) game.Advance();

        string saved = SaveSerializer.Serialize(game);
        GameState loaded = SaveSerializer.Deserialize(saved);
        Assert.Equal(Resource.Swords, loaded.Map.FindStructure(smithy.Id)!.Product);
        Assert.Equal(game.Residents.Select(r => r.ToolUses), loaded.Residents.Select(r => r.ToolUses));
        Assert.Equal(Deposits(game.Map), Deposits(loaded.Map));
        for (int i = 0; i < 2000; i++)
        {
            game.Advance();
            loaded.Advance();
        }
        Assert.Equal(SaveSerializer.Serialize(game), SaveSerializer.Serialize(loaded));
    }

    internal static IEnumerable<TilePos> Deposits(WorldMap map) =>
        from y in Enumerable.Range(0, map.Height)
        from x in Enumerable.Range(0, map.Width)
        where map.GetDeposit(new TilePos(x, y)) != Deposit.None
        select new TilePos(x, y);

    /// <summary>Builds as close to the village as possible at a suitable deposit, without waiting for workers.</summary>
    internal static Structure BuildAtDeposit(GameState game, StructureKind kind)
    {
        game.Stock[Resource.Wood] += StructureInfo.Get(kind).WoodCost;
        Structure structure = Player.Build(game, kind);
        structure.WorkDone = structure.Info.BuildWork;
        return structure;
    }

    private static GameState CreateSmithy(out Structure smithy)
    {
        GameState game = GameState.NewGame(42);
        game.Stock[Resource.Stone] = 10;
        smithy = Player.BuildFinished(game, StructureKind.Smithy);
        return game;
    }
}
