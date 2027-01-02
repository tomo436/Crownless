using Crownless.Simulation.Economy;
using Crownless.Simulation.People;
using Crownless.Simulation.Time;
using Crownless.Simulation.World;
using Xunit;

namespace Crownless.Simulation.Tests;

public class WorkplaceTests
{
    private static GameState Start(params StructureKind[] kinds)
    {
        GameState game = GameState.NewGame(42, hasDisasters: false);
        foreach (Structure old in game.Map.Structures.Where(s => s.Info.WorkSlots > 0).ToList()) game.SetPriority(old, WorkPriority.Off);
        foreach (StructureKind kind in kinds) Player.BuildFinished(game, kind);
        return game;
    }

    private static Workplaces Of(GameState game, StructureKind kind) => Workplaces.List(game).Single(w => w.Kind == kind);

    private static void Wait(GameState game)
    {
        for (int i = 0; i < GameDate.TicksPerDay; i++) game.Advance();
    }

    [Fact]
    public void JobsAreCountedPerKindOfBuilding()
    {
        GameState game = Start(StructureKind.Woodcutter, StructureKind.Woodcutter, StructureKind.Hut);
        game.Stock[Resource.Wood] = 0;
        int perBuilding = StructureInfo.Get(StructureKind.Woodcutter).WorkSlots;
        Workplaces before = Of(game, StructureKind.Woodcutter);
        Assert.Equal(before.Buildings * perBuilding, before.Slots);
        Assert.Equal(before.Slots, before.Taken + before.Free + before.Idle + before.Closed);
        Assert.DoesNotContain(Workplaces.List(game), w => w.Kind == StructureKind.Hut);

        Wait(game);
        Assert.True(Of(game, StructureKind.Woodcutter).Taken > 0);
        Assert.Equal((Workplaces.List(game).Sum(w => w.Taken), Workplaces.List(game).Sum(w => w.Slots)), Workplaces.Count(game));
    }

    [Fact]
    public void ClosedAndIdleJobsAreNotFree()
    {
        GameState game = Start(StructureKind.Bakery);
        game.Stock[Resource.Grain] = 0;
        Workplaces bakery = Of(game, StructureKind.Bakery);
        Assert.Equal((bakery.Slots, 0, 0), (bakery.Idle, bakery.Free, bakery.Closed));
        game.Stock[Resource.Grain] = 100;
        Assert.Equal(bakery.Slots, Of(game, StructureKind.Bakery).Free);
        game.SetPriority(Workplaces.FindBest(game, StructureKind.Bakery)!, WorkPriority.Off);
        Assert.Equal((0, 0, bakery.Slots), (Of(game, StructureKind.Bakery).Idle, Of(game, StructureKind.Bakery).Free, Of(game, StructureKind.Bakery).Closed));
    }

    [Fact]
    public void UnfinishedBuildingsHaveNoJobsYet()
    {
        GameState game = Start();
        int slots = Workplaces.Count(game).Slots;
        Player.BuildFinished(game, StructureKind.Quarry);
        Assert.Equal(slots + StructureInfo.Get(StructureKind.Quarry).WorkSlots, Workplaces.Count(game).Slots);
        game.Map.Structures.Last(s => s.Kind == StructureKind.Quarry).WorkDone = 0;
        Assert.Equal(slots, Workplaces.Count(game).Slots);
    }
}
