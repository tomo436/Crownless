using Crownless.Simulation.Combat;
using Crownless.Simulation.Disasters;
using Crownless.Simulation.Economy;
using Crownless.Simulation.People;
using Crownless.Simulation.Saving;
using Crownless.Simulation.Time;
using Crownless.Simulation.World;
using Xunit;

namespace Crownless.Simulation.Tests;

/// <summary>Illness, fire, drought and snowstorms, and what helps against them.</summary>
public class DisasterTests
{
    private static GameState NewGame(int residents = 4, int seed = 42)
    {
        GameState game = GameState.NewGame(seed);
        game.HasDisasters = false;
        game.Stock[Resource.Bread] = game.Stock[Resource.Coal] = 100_000;
        while (game.Residents.Count < residents) StartingVillage.AddResident(game, game.Map.Start with { Y = game.Map.Start.Y + 2 });
        return game;
    }

    private static void Advance(GameState game, int ticks)
    {
        for (int i = 0; i < ticks; i++) game.Advance();
    }

    [Fact]
    public void AnEpidemicSpreadsAndEnds()
    {
        GameState game = NewGame(40);
        DiseaseBehavior.Break(game);
        Assert.Equal(2, game.Residents.Count(r => r.IsSick));
        var ill = new HashSet<int>();
        int days = 0;
        for (; game.IsEpidemic && days < 80; days++)
        {
            Advance(game, GameDate.TicksPerDay);
            foreach (Resident r in game.Residents.Where(r => r.IsSick)) ill.Add(r.Id);
        }
        Assert.InRange(ill.Count, 3, 39);
        Assert.InRange(days, 5, 79);
        Assert.Contains(game.TakeNews(), n => n is EpidemicOver over && over.Deaths == game.EpidemicDeaths);
    }

    [Fact]
    public void TheIllRestAndTheHealthyAdultSurvives()
    {
        GameState game = NewGame();
        Player.BuildFinished(game, StructureKind.Woodcutter);
        Advance(game, 100);
        Resident patient = game.Residents.First(r => r.EmployerId is not null);
        DiseaseBehavior.Infect(game, patient);
        Assert.Null(patient.EmployerId);
        Assert.False(patient.IsAvailable);
        Assert.Equal(2, game.CallMilitia());
        float worst = 100;
        for (int i = 0; i < 8 * GameDate.TicksPerDay && patient.IsSick; i++)
        {
            game.Advance();
            worst = Math.Min(worst, patient.Health);
            Assert.True(patient.Activity is not (Activity.Working or Activity.GoingToWork));
        }
        Assert.False(patient.IsSick);
        Assert.InRange(worst, 5, 70);
        // Whoever has recovered is immune.
        DiseaseBehavior.Break(game);
        Assert.False(patient.IsSick);
    }

    [Fact]
    public void AHealerSavesTheWeak()
    {
        Assert.False(Survives(hasHealer: false));
        Assert.True(Survives(hasHealer: true));

        static bool Survives(bool hasHealer)
        {
            GameState game = NewGame(6);
            if (hasHealer) Player.BuildFinished(game, StructureKind.Healer);
            Resident patient = game.Residents[^1];
            patient.Health = 45;
            DiseaseBehavior.Infect(game, patient);
            patient.SickTicks = 6 * GameDate.TicksPerDay;
            Advance(game, 6 * GameDate.TicksPerDay);
            bool lives = game.Residents.Contains(patient);
            if (!lives) Assert.Contains(game.TakeNews(), n => n is ResidentDied { Cause: DeathCause.Disease });
            return lives;
        }
    }

    [Fact]
    public void SoldiersReturnToTheirSquadAfterAnIllness()
    {
        GameState game = NewGame(8);
        game.Stock[Resource.Swords] = 1;
        Structure barracks = Player.BuildFinished(game, StructureKind.Barracks);
        game.Recruit(barracks, SoldierKind.Swordsman);
        Advance(game, 6 * GameDate.TicksPerDay);
        Resident soldier = game.Residents.Single(r => r.IsTrainedSoldier);
        Assert.NotEqual(0, soldier.SquadId);
        DiseaseBehavior.Infect(game, soldier);
        Advance(game, 100);
        Assert.Equal(0, soldier.SquadId);
        SaveSerializer.Deserialize(SaveSerializer.Serialize(game));
        Advance(game, 8 * GameDate.TicksPerDay);
        Assert.NotEqual(0, soldier.SquadId);
    }

    [Fact]
    public void ResidentsPutOutAFireNearby()
    {
        GameState game = NewGame(8);
        Structure hut = game.Map.Structures.First(s => s.Kind == StructureKind.Hut);
        FireBehavior.Ignite(game, hut);
        Assert.False(game.CanDemolish(hut));
        int ticks = 0;
        for (; hut.IsBurning && ticks < 2000; ticks++) game.Advance();
        Assert.InRange(ticks, 20, 600);
        Assert.Contains(hut, game.Map.Structures);
        Assert.Contains(new FireExtinguished(StructureKind.Hut), game.TakeNews());
        Assert.Equal(0, hut.Damage);
    }

    [Fact]
    public void WithoutHelpABuildingBurnsDownAndTheFireSpreads()
    {
        GameState game = NewGame();
        Structure house = game.Map.Structures.First(s => s.Kind == StructureKind.LeaderHouse);
        int housing = game.Housing;
        FireBehavior.Ignite(game, house);
        bool hasSpread = false;
        for (int i = 0; i < 8000 && (!hasSpread || game.Map.Structures.Contains(house)); i++)
        {
            // Keeps burning until sparks have reached the neighbours.
            if (!hasSpread) house.Damage = 0;
            FireBehavior.Update(game);
            typeof(GameState).GetProperty(nameof(GameState.Date))!.SetValue(game, new GameDate(game.Date.Tick + 1));
            hasSpread |= game.Map.Structures.Any(s => s != house && s.IsBurning);
        }
        Assert.DoesNotContain(house, game.Map.Structures);
        Assert.True(game.Housing < housing);
        Assert.True(hasSpread);
        Assert.Contains(new BuildingBurnedDown(StructureKind.LeaderHouse), game.TakeNews());
        // The only storage and the campfire never burn.
        Assert.Contains(game.Map.Structures, s => s.Kind == StructureKind.Storage);
    }

    [Fact]
    public void AWellDoublesTheWater()
    {
        GameState game = NewGame();
        Structure hut = game.Map.Structures.First(s => s.Kind == StructureKind.Hut);
        hut.Fire = 80;
        FireBehavior.Extinguish(game, hut);
        float dry = 80 - hut.Fire;
        Player.BuildFinished(game, StructureKind.Well);
        Assert.True(FireBehavior.HasWell(game, hut.Position, FireBehavior.WellRange));
        hut.Fire = 80;
        FireBehavior.Extinguish(game, hut);
        Assert.Equal(2 * dry, 80 - hut.Fire, 0.01f);
    }

    [Fact]
    public void ADroughtCostsPartOfTheHarvestWithoutAWell()
    {
        GameState game = NewGame();
        Structure farm = Player.BuildFinished(game, StructureKind.Farmhouse);
        Assert.Equal(10, game.GetGrainPerField(farm));
        game.DroughtYear = 1;
        Assert.Equal(7, game.GetGrainPerField(farm));
        Player.BuildFinished(game, StructureKind.Well);
        Assert.True(game.IsWatered(farm));
        Assert.Equal(10, game.GetGrainPerField(farm));
    }

    [Fact]
    public void AStormCoolsFasterAndBurnsMoreCoal()
    {
        GameState game = NewGame();
        Advance(game, 3 * GameDate.TicksPerSeason + 1000);
        (int calm, float lossCalm) = Measure(game);
        game.StormTick = game.Date.Tick + 1;
        game.Advance();
        Assert.True(game.IsStorm);
        (int storm, float lossStorm) = Measure(game);
        Assert.InRange(storm, 1.7 * calm, 2.3 * calm);
        Assert.Equal(2 * lossCalm, lossStorm, 0.5f);

        static (int Coal, float Loss) Measure(GameState game)
        {
            int before = game.Stock[Resource.Coal];
            var outside = new Resident { Id = 1000, Name = "Test" };
            for (int i = 0; i < 300; i++)
            {
                game.Advance();
                Needs.Advance(outside, new Surroundings(game.Date, game.Climate, game.IsStorm), isNearFire: false, hasHome: true);
            }
            return (before - game.Stock[Resource.Coal], 100 - outside.Warmth);
        }
    }

    [Fact]
    public void DisastersComeOnlyFromTheSecondYearOnAndCanBeSwitchedOff()
    {
        foreach (bool isEnabled in new[] { true, false })
        {
            GameState game = NewGame(30, seed: 3);
            for (int i = 0; i < 25; i++) Player.BuildFinished(game, StructureKind.Hut);
            game.HasDisasters = isEnabled;
            var news = new List<News>();
            for (int i = 0; i < 6 * GameDate.TicksPerYear && !game.IsLost; i++)
            {
                game.Advance();
                if (game.Successor is null && game.Residents.FirstOrDefault(r => r is { IsLeader: false, IsChild: false }) is { } next) game.NameSuccessor(next);
                foreach (News item in game.TakeNews().Where(n => n is EpidemicStarted or FireBrokeOut or DroughtStarted or StormStarted))
                {
                    Assert.True(game.Date.Year >= 2);
                    news.Add(item);
                }
            }
            if (isEnabled) Assert.True(news.Select(n => n.GetType()).Distinct().Count() >= 3, $"Year {game.Date.Year}, {game.Residents.Count} left: {string.Join(", ", news)}");
            else Assert.Empty(news);
        }
    }

    [Fact]
    public void DisastersSurviveSaving()
    {
        GameState game = NewGame(20);
        DiseaseBehavior.Break(game);
        FireBehavior.Ignite(game, game.Map.Structures.First(s => s.Kind == StructureKind.Hut));
        game.StormTick = 500;
        game.DroughtYear = 1;
        Advance(game, 40);
        GameState loaded = SaveSerializer.Deserialize(SaveSerializer.Serialize(game));
        Assert.True(loaded.IsEpidemic && !loaded.HasDisasters);
        Assert.Contains(loaded.Map.Structures, s => s.IsBurning);
        for (int i = 0; i < 1000; i++)
        {
            game.Advance();
            loaded.Advance();
        }
        Assert.Equal(SaveSerializer.Serialize(game), SaveSerializer.Serialize(loaded));
    }
}
