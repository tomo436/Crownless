using Crownless.Simulation.Economy;
using Crownless.Simulation.People;
using Crownless.Simulation.Time;
using Crownless.Simulation.World;
using Xunit;

namespace Crownless.Simulation.Tests;

public class ResidentTests
{
    [Fact]
    public void VillageStartsWithLeaderAndThreeFollowers()
    {
        GameState game = NewGame();
        Assert.Equal(4, game.Residents.Count);
        Assert.Single(game.Residents, r => r.IsLeader);
        Assert.Equal(4, game.Residents.Select(r => r.Name).Distinct().Count());
        Assert.All(game.Residents, r =>
        {
            Assert.InRange(r.AgeAt(game.Date), 18, 40);
            Assert.InRange(r.Traits.Count, 1, 2);
            Assert.Equal(r.Traits.Count, r.Traits.Distinct().Count());
        });
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(42)]
    [InlineData(1337)]
    [InlineData(int.MaxValue)]
    public void EveryBuildingCanBeReached(int seed)
    {
        GameState game = GameState.NewGame(seed);
        foreach (Structure structure in game.Map.Structures)
        {
            Assert.All(game.Residents, r => Assert.NotNull(game.Pathfinder.FindPath(r.Tile, structure.AccessTiles.ToList())));
        }
    }

    [Fact]
    public void PeopleAgeTwoYearsPerGameYear()
    {
        GameState game = NewGame();
        Resident resident = game.Residents[0];
        Assert.Equal(resident.AgeAt(game.Date) + 2, resident.AgeAt(new GameDate(GameDate.TicksPerYear)));
    }

    [Fact]
    public void WithEnoughFoodEveryoneSurvivesThreeYears()
    {
        GameState game = NewGame();
        game.HasDisasters = false;
        // Without a free bed nobody has children.
        foreach (Structure hut in game.Map.Structures.Where(s => s.Kind == StructureKind.LeaderHouse).ToList()) game.Map.RemoveStructure(hut);
        game.Stock[Resource.Bread] = 10_000;
        game.Stock[Resource.Coal] = 10_000;
        for (int i = 0; i < GameDate.TicksPerYear * 3; i++)
        {
            game.Advance();
            Assert.All(game.Residents, r => Assert.True(r is { Satiety: > 0, Warmth: > 0, Health: > 50 }, $"Tick {i}: {r.Name}"));
        }
        Assert.Equal(4, game.Residents.Count);
        // Four people, two thirds of a meal per day, 120 days.
        Assert.InRange(10_000 - game.Stock.Food, 300, 330);
    }

    [Fact]
    public void WithoutFoodPeopleStarve()
    {
        GameState game = NewGame();
        game.Stock[Resource.Bread] = 0;
        List<ResidentDied> news = Run(game, GameDate.TicksPerDay * 12);
        Assert.Empty(game.Residents);
        Assert.Equal(4, news.Count);
        Assert.All(news, n => Assert.Equal(DeathCause.Hunger, n.Cause));
        Assert.Single(news, n => n.WasLeader);
    }

    [Fact]
    public void WithoutFirePeopleFreezeInWinterButNotInSummer()
    {
        Assert.NotEmpty(FarFromFire(GameDate.TicksPerSeason).Residents);
        GameState winter = FarFromFire(GameDate.TicksPerSeason * 3);
        Assert.Empty(winter.Residents);
        Assert.All(winter.TakeNews().OfType<ResidentDied>(), n => Assert.Equal(DeathCause.Cold, n.Cause));

        static GameState FarFromFire(long startTick)
        {
            // A map without any buildings, so without a fire too.
            var game = new GameState(WorldGenerator.Generate(42, 64, 64), new GameDate(startTick), new GameRandom(1));
            StartingVillage.AddResident(game, game.Map.Start);
            for (int i = 0; i < GameDate.TicksPerDay * 7; i++)
            {
                game.Advance();
                foreach (Resident r in game.Residents) r.Satiety = 100;
            }
            return game;
        }
    }

    [Fact]
    public void DeathMakesOthersSad()
    {
        GameState game = NewGame();
        game.Residents[1].Satiety = 0;
        game.Residents[1].Health = 0.01f;
        float before = game.Residents[0].Contentment;
        game.Advance();
        Assert.Equal(3, game.Residents.Count);
        Assert.InRange(game.Residents[0].Contentment, before - 21, before - 19);
        Assert.Single(game.TakeNews().OfType<ResidentDied>());
        Assert.Empty(game.TakeNews());
    }

    [Fact]
    public void MovementIsContinuousAndStaysOnWalkableGround()
    {
        GameState game = NewGame();
        Dictionary<int, TilePos> last = game.Residents.ToDictionary(r => r.Id, r => r.Tile);
        var visited = new HashSet<TilePos>();
        for (int i = 0; i < GameDate.TicksPerSeason; i++)
        {
            game.Advance();
            foreach (Resident r in game.Residents)
            {
                Assert.True(game.Map.IsWalkable(r.Tile));
                Assert.True(Math.Abs(r.Tile.X - last[r.Id].X) <= 1 && Math.Abs(r.Tile.Y - last[r.Id].Y) <= 1);
                Assert.True(r.NextTile is null || r.StepElapsed < r.StepDuration);
                last[r.Id] = r.Tile;
                visited.Add(r.Tile);
            }
        }
        Assert.True(visited.Count > 60, $"Only {visited.Count} tiles visited.");
    }

    [Fact]
    public void NamesStayUniqueInLargeVillages()
    {
        GameState game = NewGame();
        for (int i = 0; i < 300; i++) StartingVillage.AddResident(game, game.Residents[0].Tile);
        Assert.Equal(304, game.Residents.Select(r => r.Name).Distinct().Count());
        Assert.Equal(304, game.Residents.Select(r => r.Id).Distinct().Count());
    }

    private static GameState NewGame() => GameState.NewGame(WorldGenerator.Generate(42, 64, 64));

    private static List<ResidentDied> Run(GameState game, int ticks)
    {
        for (int i = 0; i < ticks; i++) game.Advance();
        return [.. game.TakeNews().OfType<ResidentDied>()];
    }

    [Fact]
    public void WomenAndMenHaveTheirOwnNames()
    {
        GameState game = GameState.NewGame(42);
        for (int i = 0; i < 200; i++) StartingVillage.AddResident(game, game.Map.Start with { Y = game.Map.Start.Y + 2 });
        HashSet<string> women = game.Residents.Where(r => r.IsFemale).Select(r => r.Name.Split(' ')[0]).ToHashSet();
        HashSet<string> men = game.Residents.Where(r => !r.IsFemale).Select(r => r.Name.Split(' ')[0]).ToHashSet();
        Assert.InRange(game.Residents.Count(r => r.IsFemale), 70, 130);
        Assert.Empty(women.Intersect(men));
        Assert.Equal(game.Residents.Count, game.Residents.Select(r => r.Name).Distinct().Count());
    }
}
