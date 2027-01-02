using System.Text.Json.Nodes;
using Crownless.Simulation.Combat;
using Crownless.Simulation.People;
using Crownless.Simulation.Saving;
using Crownless.Simulation.Time;
using Crownless.Simulation.World;
using Xunit;

namespace Crownless.Simulation.Tests;

public class SquadTests
{
    [Fact]
    public void AlarmCallsEveryoneAwayFromWork()
    {
        GameState game = CreateGame(20);
        for (int i = 0; i < 4; i++) Player.BuildFinished(game, StructureKind.Woodcutter);
        Player.BuildFinished(game, StructureKind.HunterLodge);
        Advance(game, 200);
        Resident hunter = game.Residents.First(r => r.EmployerId == game.Map.Structures[^1].Id);
        Resident wounded = game.Residents.Last(r => r != hunter);
        wounded.IsWounded = true;
        wounded.Health = 45;

        Assert.Equal(game.Residents.Count - 2, game.CallMilitia());
        Assert.Equal(0, game.CallMilitia());
        Assert.All(game.Squads, s => Assert.InRange(game.GetMembers(s).Count(), 1, Squad.MaxMembers));
        Assert.Equal((0, 0), (game.Leader!.SquadId, wounded.SquadId));
        Assert.Equal((Weapon.Bow, 0), (hunter.Weapon, hunter.EmployerId ?? 0));

        Advance(game, 400);
        Assert.All(game.Residents.Where(r => r.SquadId != 0), r => Assert.Null(r.EmployerId));
        List<Resident> onGuard = game.Residents.Where(r => r.Activity == Activity.OnGuard).ToList();
        Assert.True(onGuard.Count >= 15, $"{onGuard.Count} on guard");
        Assert.Equal(onGuard.Count, onGuard.Select(r => r.Tile).Distinct().Count());

        foreach (Squad squad in game.Squads.ToList()) game.Dismiss(squad);
        Assert.Empty(game.Squads);
        Advance(game, 100);
        Assert.All(game.Residents, r => Assert.Equal((0, Weapon.None), (r.SquadId, r.Weapon)));
        Assert.Contains(game.Residents, r => r.EmployerId is not null);
    }

    [Fact]
    public void SquadGoesWhereItIsSentAndHolds()
    {
        GameState game = CreateGame(7);
        game.CallMilitia();
        Squad squad = Assert.Single(game.Squads);
        TilePos goal = game.Map.Start with { X = game.Map.Start.X + 20 };
        Assert.Equal(OrderResult.Ok, game.Send(squad, goal));
        Advance(game, 300);
        Assert.All(game.GetMembers(squad), m => Assert.True(Fighting.Distance(m.Tile, goal) <= 3 && m.Activity == Activity.OnGuard));
        Assert.Equal(OrderResult.Unreachable, game.Send(squad, new TilePos(0, 0)));
        Assert.Equal(OrderResult.Unreachable, game.Send(squad, new TilePos(-3, 5)));

        game.Send(squad, game.Map.Start);
        Advance(game, 30);
        game.Hold(squad);
        Advance(game, 60);
        Assert.True(squad.Position.X > game.Map.Start.X + 8);
        Assert.All(game.GetMembers(squad), m => Assert.True(Fighting.Distance(m.Tile, squad.Position) <= 4));
    }

    [Fact]
    public void NobodyJumpsWhenOrdersChange()
    {
        GameState game = CreateGame(7);
        AddAnimal(game, AnimalKind.Bear, 25);
        game.CallMilitia();
        Squad squad = game.Squads[0];
        var before = game.Residents.ToDictionary(r => r.Id, Position);
        for (int i = 0; i < 1200 && game.Squads.Count > 0; i++)
        {
            if (i % 50 == 0) game.Send(squad, game.Map.Start with { X = game.Map.Start.X + 10 + i % 7 });
            if (i % 50 == 17 && game.Animals.Count > 0) game.Attack(squad, game.Animals[0]);
            if (i % 50 == 33) game.Retreat(squad);
            if (i == 1100) game.Dismiss(squad);
            game.Advance();
            foreach (Resident resident in game.Residents)
            {
                (float x, float y) = Position(resident);
                (float oldX, float oldY) = before[resident.Id];
                Assert.True(Math.Abs(x - oldX) < 0.6f && Math.Abs(y - oldY) < 0.6f, $"{resident.Name} jumps in tick {i}: {resident.Activity}");
                before[resident.Id] = (x, y);
            }
        }

        static (float X, float Y) Position(Resident r)
        {
            if (r.NextTile is not { } next || r.StepDuration == 0) return (r.Tile.X, r.Tile.Y);
            float part = r.StepElapsed / (float)r.StepDuration;
            return (r.Tile.X + (next.X - r.Tile.X) * part, r.Tile.Y + (next.Y - r.Tile.Y) * part);
        }
    }

    [Theory]
    [InlineData(AnimalKind.Wolf, 3)]
    [InlineData(AnimalKind.Bear, 1)]
    public void SquadDefeatsAnimalsAndThenHolds(AnimalKind kind, int count)
    {
        GameState game = CreateGame(7);
        game.CallMilitia();
        Squad squad = game.Squads[0];
        for (int i = 0; i < count; i++) AddAnimal(game, kind, 22 + i);
        Assert.Equal(OrderResult.Ok, game.Attack(squad, game.Animals[0]));
        for (int i = 0; i < 1000 && squad.Order == SquadOrder.Attack; i++) game.Advance();

        Assert.Equal(SquadOrder.Hold, squad.Order);
        Assert.Equal(0, game.Chronicle.Deaths);
        Assert.All(game.Animals, a => Assert.True(a.IsLeaving));
    }

    [Fact]
    public void EveryFighterHasHisOwnTile()
    {
        GameState game = CreateGame(7);
        game.CallMilitia();
        Squad squad = game.Squads[0];
        for (int i = 0; i < 4; i++) AddAnimal(game, AnimalKind.Wolf, 16 + i);
        game.Attack(squad, game.Animals[0]);
        int shared = 0;
        for (int i = 0; i < 600 && squad.Order == SquadOrder.Attack; i++)
        {
            game.Advance();
            List<TilePos> tiles = [.. game.GetMembers(squad).Where(m => m.NextTile is null).Select(m => m.Tile), .. game.Animals.Where(a => a.NextTile is null).Select(a => a.Tile)];
            // For one tick two may arrive at the same time, then one sidesteps.
            shared = tiles.Distinct().Count() == tiles.Count ? 0 : shared + 1;
            Assert.True(shared <= 1, $"Tick {i}: two are standing on one tile");
        }
    }

    [Fact]
    public void HoldingSquadDefendsItsPlace()
    {
        GameState game = CreateGame(7);
        game.CallMilitia();
        game.Send(game.Squads[0], game.Map.Start with { X = game.Map.Start.X + 16 });
        Advance(game, 200);
        AddAnimal(game, AnimalKind.Wolf, 22);
        Advance(game, 200);
        Assert.All(game.Animals, a => Assert.True(a.IsLeaving));
        Assert.True(game.Squads[0].Morale > 50);
    }

    [Fact]
    public void HeavyLossesRoutTheSquad()
    {
        GameState game = CreateGame(7);
        game.CallMilitia();
        Squad squad = game.Squads[0];
        game.Send(squad, game.Map.Start with { X = game.Map.Start.X + 20 });
        Advance(game, 300);
        squad.Morale = 60;
        foreach (Resident member in game.GetMembers(squad).Take(3).ToList())
        {
            member.Health = 20;
            member.IsWounded = true;
            SquadBehavior.Lose(game, member);
        }
        game.Advance();
        Assert.True(squad.IsRouted);
        Assert.Equal(SquadOrder.Retreat, squad.Order);
        Assert.Equal(squad.Id, Assert.Single(game.TakeNews().OfType<SquadRouted>()).SquadId);
        Assert.Equal(OrderResult.Routed, game.Send(squad, game.Map.Start));
        Assert.Equal(OrderResult.Routed, game.Hold(squad));

        // By the fire the squad takes heart again.
        Advance(game, 1000);
        Assert.False(squad.IsRouted);
        Assert.All(game.GetMembers(squad), m => Assert.True(Fighting.IsProtected(game, m.Tile)));
        Assert.Equal(OrderResult.Ok, game.Hold(squad));
    }

    [Fact]
    public void LeaderNearbyRaisesMoraleAndSoftensLosses()
    {
        Assert.True(MoraleAfterLoss(leaderDistance: 1) > MoraleAfterLoss(leaderDistance: 30) + 10);

        static float MoraleAfterLoss(int leaderDistance)
        {
            GameState game = CreateGame(7);
            ResidentBehavior.Stop(game.Leader!);
            game.Leader!.Tile = game.Map.Start with { X = game.Map.Start.X + leaderDistance };
            game.CallMilitia();
            Squad squad = game.Squads[0];
            SquadBehavior.Lose(game, game.GetMembers(squad).First());
            return squad.Morale;
        }
    }

    [Fact]
    public void MilitiaEatsAndWarmsUpInWinter()
    {
        GameState game = CreateGame(7);
        game.Stock[Economy.Resource.Coal] = 500;
        game.Stock[Economy.Resource.Bread] = 500;
        Advance(game, 3 * GameDate.TicksPerSeason);
        foreach (Animal animal in game.Animals.ToList()) game.RemoveAnimal(animal);
        game.CallMilitia();
        game.Send(game.Squads[0], game.Map.Start with { X = game.Map.Start.X + 16 });
        for (int i = 0; i < 8 * GameDate.TicksPerDay; i++)
        {
            foreach (Animal animal in game.Animals.ToList()) game.RemoveAnimal(animal);
            game.Advance();
        }
        Assert.Equal(0, game.Chronicle.Deaths);
        Assert.NotEmpty(game.Squads);
    }

    [Fact]
    public void SuccessorLeavesTheSquad()
    {
        GameState game = CreateGame(7);
        Resident heir = game.Residents[3];
        game.NameSuccessor(heir);
        game.CallMilitia();
        game.Leader!.Health = 0;
        game.Advance();
        Assert.Same(heir, game.Leader);
        Assert.Equal(0, heir.SquadId);
    }

    [Fact]
    public void SquadsSurviveSaving()
    {
        GameState game = CreateGame(14);
        game.CallMilitia();
        AddAnimal(game, AnimalKind.Bear, 20);
        game.Attack(game.Squads[0], game.Animals[0]);
        game.Send(game.Squads[1], game.Map.Start with { X = game.Map.Start.X + 9 });
        Advance(game, 120);

        string saved = SaveSerializer.Serialize(game);
        GameState loaded = SaveSerializer.Deserialize(saved);
        Assert.Equal(saved, SaveSerializer.Serialize(loaded));
        Advance(game, 1500);
        Advance(loaded, 1500);
        Assert.Equal(SaveSerializer.Serialize(game), SaveSerializer.Serialize(loaded));

        JsonNode broken = JsonNode.Parse(saved)!;
        broken["Village"]!["Squads"]!.AsArray().RemoveAt(0);
        Assert.Throws<SaveFormatException>(() => SaveSerializer.Deserialize(broken.ToJsonString()));
    }

    /// <summary>A village in world 42 with open land to the east.</summary>
    private static GameState CreateGame(int residents)
    {
        GameState game = TestWorld.NewGameWithPlain();
        while (game.Residents.Count < residents) StartingVillage.AddResident(game, game.Map.Start with { Y = game.Map.Start.Y + 2 });
        return game;
    }

    private static void AddAnimal(GameState game, AnimalKind kind, int x)
    {
        TilePos tile = game.Map.Start with { X = game.Map.Start.X + x };
        game.AddAnimal(new Animal(kind) { Id = game.NextAnimalId++, Tile = tile, Home = tile, LeavesTick = 100_000 });
    }

    private static void Advance(GameState game, int ticks)
    {
        for (int i = 0; i < ticks; i++) game.Advance();
    }
}
