using Crownless.Simulation.Economy;
using Crownless.Simulation.People;
using Crownless.Simulation.Saving;
using Crownless.Simulation.Time;
using Crownless.Simulation.World;
using Xunit;

namespace Crownless.Simulation.Tests;

public class EndingTests
{
    /// <summary>The benchmark for difficulty: careful players grow and lose at most one resident to the wolves in the first winter.</summary>
    [Theory]
    [InlineData(42)]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(1337)]
    public void CarefulPlayerReachesTheGoalOfTheFirstYear(int seed)
    {
        GameState game = GameState.NewGame(seed);
        new Player(game, Player.GrowingPlan) { Recruits = true, MinDaysOfFood = 8 }.Play(GameDate.TicksPerYear);
        Assert.True(game.Residents.Count >= 10);
        IReadOnlyList<News> news = game.TakeNews();
        Assert.True(game.Chronicle.Deaths <= 1);
        Assert.All(news.OfType<ResidentDied>(), d => Assert.Equal((DeathCause.WildAnimal, false), (d.Cause, d.WasLeader)));
        Assert.Equal(1, Assert.Single(news.OfType<WinterSurvived>()).Year);
        Assert.Contains(news.OfType<WinterIsNear>(), w => w.Days == 3);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1000, false)]
    public void MissingCoalIsAnnouncedWhenAutumnBegins(int coal, bool warns)
    {
        GameState game = GameState.NewGame(42);
        game.Stock[Resource.Bread] = 1000;
        game.Stock[Resource.Coal] = coal;
        for (int i = 0; i < 2 * GameDate.TicksPerSeason + 1; i++) game.Advance();
        Assert.Equal(warns, game.TakeNews().OfType<WinterIsNear>().Any(w => w is { Days: 10, DaysOfCoal: < 10 }));
        for (int i = 0; i < 8 * GameDate.TicksPerDay; i++) game.Advance();
        Assert.Equal(3, Assert.Single(game.TakeNews().OfType<WinterIsNear>()).Days);
    }

    [Theory]
    [InlineData(42)]
    [InlineData(99)]
    public void VillageWithoutCoalIsLostInTheFirstWinter(int seed)
    {
        GameState game = GameState.NewGame(seed);
        StructureKind[] plan = [StructureKind.Farmhouse, StructureKind.Woodcutter, StructureKind.Bakery, StructureKind.HunterLodge];
        new Player(game, plan) { Recruits = true, MinDaysOfFood = 8 }.Play(GameDate.TicksPerYear);
        Assert.True(game.IsLost);
        Assert.DoesNotContain(game.TakeNews(), n => n is WinterSurvived);
    }

    [Fact]
    public void SuccessorTakesOver()
    {
        GameState game = GameState.NewGame(42);
        Resident old = game.Leader!, heir = game.Residents[2];
        game.NameSuccessor(heir);
        Assert.Same(heir, game.Successor);
        Kill(game, old);

        Assert.Same(heir, game.Leader);
        Assert.Null(game.Successor);
        Assert.False(game.IsLost);
        Assert.Equal(1, game.Chronicle.Deaths);
        Assert.Equal(heir.Name, Assert.Single(game.TakeNews().OfType<LeaderSucceeded>()).Name);
        Assert.Equal(OrderResult.Ok, game.SendLeader(game.Map.Start with { X = game.Map.Start.X + 5 }));
    }

    [Fact]
    public void WithoutSuccessorTheGameIsLost()
    {
        GameState game = GameState.NewGame(42);
        Resident heir = game.Residents[1];
        game.NameSuccessor(heir);
        Kill(game, heir);
        Assert.Null(game.Successor);
        Assert.False(game.IsLost);
        Kill(game, game.Leader!);
        Assert.True(game.IsLost);
        Assert.Equal(2, game.Residents.Count);
    }

    [Fact]
    public void LeaderAndHeirCanDieTogether()
    {
        GameState game = GameState.NewGame(42);
        game.NameSuccessor(game.Residents[1]);
        game.Residents[1].Satiety = 0;
        game.Residents[1].Health = 0.01f;
        Kill(game, game.Leader!);
        Assert.True(game.IsLost);
    }

    [Fact]
    public void OnlyResidentsCanBecomeSuccessor()
    {
        GameState game = GameState.NewGame(42);
        Assert.Throws<ArgumentException>(() => game.NameSuccessor(game.Leader!));
        Assert.Throws<ArgumentException>(() => game.NameSuccessor(GameState.NewGame(1).Residents[1]));
    }

    [Fact]
    public void ForecastMatchesRealConsumption()
    {
        GameState game = GameState.NewGame(42);
        game.Stock[Resource.Bread] = 1000;
        for (int i = 0; i < GameDate.TicksPerSeason * 3; i++) game.Advance();

        game.Stock[Resource.Bread] = 40;
        game.Stock[Resource.Coal] = Provisions.CoalForWinter(4) / 2;
        Assert.Equal(5, Provisions.DaysOfCoal(game));
        Assert.Equal(15, Provisions.DaysOfFood(game), 3);
        int ticks = 0;
        for (; game.FireBurns || ticks == 0; ticks++) game.Advance();
        Assert.InRange(ticks / (float)GameDate.TicksPerDay, 4.8f, 5.2f);
    }

    [Fact]
    public void SuccessorAndChronicleSurviveSaving()
    {
        GameState game = GameState.NewGame(42);
        game.NameSuccessor(game.Residents[3]);
        game.Chronicle.Deaths = 7;
        game.Chronicle.Recruited = 5;
        game.Chronicle.MostResidents = 12;
        GameState loaded = SaveSerializer.Deserialize(SaveSerializer.Serialize(game));
        Assert.Equal(game.Successor!.Id, loaded.Successor!.Id);
        Assert.Equal((12, 5, 7), (loaded.Chronicle.MostResidents, loaded.Chronicle.Recruited, loaded.Chronicle.Deaths));
    }

    [Theory]
    [InlineData(4, 20f)]
    [InlineData(41, 5f)]
    public void ALargeVillageMournsLess(int residents, float grief)
    {
        GameState game = GameState.NewGame(42);
        while (game.Residents.Count < residents) StartingVillage.AddResident(game, game.Map.Start with { Y = game.Map.Start.Y + 2 });
        Resident witness = game.Leader!;
        witness.Contentment = 60;
        Kill(game, game.Residents[^1]);
        Assert.InRange(witness.Contentment, 60 - grief - 1, 60 - grief + 1);
    }

    private static void Kill(GameState game, Resident resident)
    {
        resident.Satiety = 0;
        resident.Health = 0.01f;
        game.Advance();
        Assert.DoesNotContain(resident, game.Residents);
    }
}
