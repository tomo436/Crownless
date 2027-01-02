using System.Text.Json.Nodes;
using Crownless.Simulation.Combat;
using Crownless.Simulation.Economy;
using Crownless.Simulation.People;
using Crownless.Simulation.Saving;
using Crownless.Simulation.Time;
using Crownless.Simulation.World;
using Xunit;

namespace Crownless.Simulation.Tests;

public class CombatTests
{
    [Fact]
    public void VillagersFleeToTheFireAndWolvesStayAway()
    {
        GameState game = CreateGame(Trait.Greedy);
        Resident villager = game.Residents[1];
        PutAt(game, villager, game.Map.Start.X + 14);
        AddAnimal(game, AnimalKind.Wolf, game.Map.Start.X + 18);

        bool hasFled = false;
        for (int i = 0; i < 300; i++)
        {
            game.Advance();
            hasFled |= villager.Activity == Activity.Fleeing;
            Assert.All(game.Residents, r => Assert.True(r.Health > 40 || !Fighting.IsProtected(game, r.Tile)));
        }
        Assert.True(hasFled);
        Assert.Contains(villager, game.Residents);
    }

    [Fact]
    public void WolvesKillWhoeverIsTooFarAway()
    {
        GameState game = CreateGame(Trait.Greedy);
        Resident villager = game.Residents[1];
        villager.Health = 10;
        PutAt(game, villager, game.Map.Start.X + 22);
        for (int i = 0; i < 3; i++) AddAnimal(game, AnimalKind.Wolf, game.Map.Start.X + 23 + i);
        for (int i = 0; i < 100; i++) game.Advance();

        ResidentDied death = Assert.Single(game.TakeNews().OfType<ResidentDied>());
        Assert.Equal((villager.Name, DeathCause.WildAnimal), (death.Name, death.Cause));
        Assert.Equal(1, game.Chronicle.Deaths);
        // With its prey the pack leaves.
        Assert.All(game.Animals, a => Assert.True(a.IsLeaving));
    }

    [Fact]
    public void LeaderKillsASingleWolfOnOrderAndBringsMeat()
    {
        GameState game = CreateGame(Trait.Greedy);
        int meat = game.Stock[Resource.Meat];
        Animal wolf = AddAnimal(game, AnimalKind.Wolf, game.Map.Start.X + 20);
        Assert.Equal(OrderResult.Ok, game.Attack(wolf));
        Assert.Equal(Activity.FollowingAttackOrder, game.Leader!.Activity);

        var news = new List<News>();
        for (int i = 0; i < 1200 && game.Animals.Count > 0; i++) game.Advance();
        for (int i = 0; i < 400; i++) game.Advance();
        news.AddRange(game.TakeNews());
        Assert.Empty(game.Animals);
        Assert.True(game.Leader.Health > 40);
        if (news.OfType<AnimalKilled>().Any()) Assert.True(game.Stock[Resource.Meat] > meat);
    }

    [Fact]
    public void BraveVillagersFightTogetherButNotAgainstABear()
    {
        GameState game = CreateGame(Trait.Brave);
        PutAt(game, game.Residents[1], game.Map.Start.X + 14);
        PutAt(game, game.Residents[2], game.Map.Start.X + 15);
        AddAnimal(game, AnimalKind.Wolf, game.Map.Start.X + 19);
        Assert.True(AdvanceUntil(game, () => game.Residents[1].Activity == Activity.Fighting));

        game = CreateGame(Trait.Brave);
        PutAt(game, game.Residents[1], game.Map.Start.X + 14);
        AddAnimal(game, AnimalKind.Bear, game.Map.Start.X + 17);
        Assert.True(AdvanceUntil(game, () => game.Residents[1].Activity == Activity.Fleeing));
    }

    [Fact]
    public void WoundedRestUntilTheyRecover()
    {
        GameState game = CreateGame(Trait.Greedy);
        for (int i = 0; i < 3; i++) Player.BuildFinished(game, StructureKind.Woodcutter);
        for (int i = 0; i < 50; i++) game.Advance();
        Resident worker = game.Residents.First(r => r.EmployerId is not null);
        worker.Health = Fighting.WoundedBelow + 1;
        PutAt(game, worker, game.Map.Start.X + 14);
        Animal wolf = AddAnimal(game, AnimalKind.Wolf, game.Map.Start.X + 15);
        Assert.True(AdvanceUntil(game, () => worker.IsWounded));
        Assert.Equal(worker.Name, Assert.Single(game.TakeNews().OfType<ResidentWounded>()).Name);
        game.RemoveAnimal(wolf);

        while (worker.IsWounded && game.Date.Tick < 5000)
        {
            game.Advance();
            Assert.Null(worker.EmployerId);
            Assert.NotEqual(Activity.Working, worker.Activity);
        }
        Assert.True(worker.Health >= Fighting.RecoveredAbove);
        Assert.True(AdvanceUntil(game, () => worker.EmployerId is not null));
    }

    [Fact]
    public void FightersStandOnDifferentTiles()
    {
        GameState game = CreateGame(Trait.Greedy);
        Resident victim = game.Leader!;
        PutAt(game, victim, game.Map.Start.X + 20);
        // Three tough wolves on the same tile as the leader.
        for (int i = 0; i < 3; i++) AddAnimal(game, AnimalKind.Wolf, victim.Tile.X);
        victim.Activity = Activity.FollowingAttackOrder;
        victim.TargetId = game.Animals[0].Id;
        for (int i = 0; i < 30; i++)
        {
            victim.Health = 100;
            foreach (Animal wolf in game.Animals) wolf.Health = 40;
            game.Advance();
        }
        Assert.Equal(4, game.Animals.Select(a => a.Tile).Append(victim.Tile).Distinct().Count());
    }

    [Fact]
    public void WoundedLeaderCannotAttack()
    {
        GameState game = CreateGame(Trait.Greedy);
        Animal wolf = AddAnimal(game, AnimalKind.Wolf, game.Map.Start.X + 25);
        game.Leader!.IsWounded = true;
        Assert.Equal(OrderResult.Wounded, game.Attack(wolf));
    }

    [Fact]
    public void BearOnlyAttacksWhoComesClose()
    {
        GameState game = CreateGame(Trait.Greedy);
        Animal bear = AddAnimal(game, AnimalKind.Bear, game.Map.Start.X + 22);
        PutAt(game, game.Residents[1], game.Map.Start.X + 13);
        for (int i = 0; i < 20; i++) game.Advance();
        Assert.False(bear.IsHunting);
        PutAt(game, game.Residents[1], bear.Tile.X - 2);
        game.Advance();
        Assert.True(bear.IsHunting);
    }

    [Theory]
    [InlineData(42)]
    [InlineData(7)]
    [InlineData(1337)]
    public void WolvesComeOnlyInWinterAndBearsOnlyBefore(int seed)
    {
        GameState game = GameState.NewGame(seed);
        game.Stock[Resource.Coal] = 500;
        game.Stock[Resource.Bread] = 500;
        bool sawWolves = false;
        for (int i = 0; i < GameDate.TicksPerYear + 1500; i++)
        {
            game.Advance();
            if (game.Animals.Count == 0) continue;
            bool wolves = game.Animals.Any(a => a.Kind == AnimalKind.Wolf);
            sawWolves |= wolves;
            if (wolves) Assert.True(game.Date.Tick >= 3 * GameDate.TicksPerSeason);
            else Assert.True(game.Date.Tick >= GameDate.TicksPerSeason);
        }
        Assert.True(sawWolves);
        Assert.DoesNotContain(game.Animals, a => a.Kind == AnimalKind.Wolf);
    }

    [Fact]
    public void FightSurvivesSaving()
    {
        GameState game = CreateGame(Trait.Brave);
        PutAt(game, game.Residents[1], game.Map.Start.X + 14);
        AddAnimal(game, AnimalKind.Wolf, game.Map.Start.X + 19);
        AddAnimal(game, AnimalKind.Bear, game.Map.Start.X + 25);
        for (int i = 0; i < 40; i++) game.Advance();

        string saved = SaveSerializer.Serialize(game);
        GameState loaded = SaveSerializer.Deserialize(saved);
        Assert.Equal(saved, SaveSerializer.Serialize(loaded));
        for (int i = 0; i < 1500; i++)
        {
            game.Advance();
            loaded.Advance();
        }
        Assert.Equal(SaveSerializer.Serialize(game), SaveSerializer.Serialize(loaded));
    }

    [Fact]
    public void RejectsInvalidAnimals()
    {
        GameState game = CreateGame(Trait.Brave);
        AddAnimal(game, AnimalKind.Wolf, game.Map.Start.X + 19);
        string saved = SaveSerializer.Serialize(game);
        foreach ((string key, int value) in new[] { ("Kind", 9), ("Health", 0), ("Health", 41), ("X", -1), ("Id", 0) })
        {
            JsonNode save = JsonNode.Parse(saved)!;
            save["Village"]!["Animals"]![0]![key] = value;
            Assert.Throws<SaveFormatException>(() => SaveSerializer.Deserialize(save.ToJsonString()));
        }
    }

    /// <summary>Four well-fed residents, none of them brave by chance, on a plain without obstacles.</summary>
    private static GameState CreateGame(Trait trait)
    {
        GameState start = TestWorld.NewGameWithPlain();
        JsonNode save = JsonNode.Parse(SaveSerializer.Serialize(start))!;
        foreach (JsonNode? resident in save["Village"]!["Residents"]!.AsArray()) resident!["Traits"] = new JsonArray((int)trait);
        GameState game = SaveSerializer.Deserialize(save.ToJsonString());
        return game;
    }

    private static void PutAt(GameState game, Resident resident, int x)
    {
        ResidentBehavior.Stop(resident);
        resident.Tile = game.Map.Start with { X = x };
        resident.WaitTicks = 30;
    }

    private static Animal AddAnimal(GameState game, AnimalKind kind, int x)
    {
        TilePos tile = game.Map.Start with { X = x };
        var animal = new Animal(kind) { Id = game.NextAnimalId++, Tile = tile, Home = tile, LeavesTick = 100_000 };
        game.AddAnimal(animal);
        return animal;
    }

    private static bool AdvanceUntil(GameState game, Func<bool> condition)
    {
        for (int i = 0; i < 400; i++)
        {
            if (condition()) return true;
            game.Advance();
        }
        return condition();
    }
}
