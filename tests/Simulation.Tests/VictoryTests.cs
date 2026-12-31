using System.Text.Json.Nodes;
using Crownless.Simulation.Economy;
using Crownless.Simulation.Neighbors;
using Crownless.Simulation.Realms;
using Crownless.Simulation.Saving;
using Crownless.Simulation.Time;
using Crownless.Simulation.Victory;
using Xunit;

namespace Crownless.Simulation.Tests;

/// <summary>The three goals of the game.</summary>
public class VictoryTests
{
    private static GameState NewGame()
    {
        GameState game = GameState.NewGame(42, hasDisasters: false);
        game.Stock[Resource.Bread] = game.Stock[Resource.Coal] = 100;
        return game;
    }

    private static List<VictoryGoal> StartDay(GameState game)
    {
        game.TakeNews();
        VictoryBehavior.StartDay(game);
        return game.TakeNews().OfType<GoalReached>().Select(g => g.Goal).ToList();
    }

    [Fact]
    public void ThreeVassalsMakeAKingdomOnlyWithoutALord()
    {
        GameState game = NewGame();
        foreach (Neighbor village in game.Neighbors.Take(2)) RealmBehavior.Adopt(game, village, 60);
        Assert.Empty(StartDay(game));

        RealmBehavior.Adopt(game, game.Neighbors[2], 60);
        game.Lord = new Lord { KingdomId = game.Neighbors[3].Id, Tribute = TributeLevel.Low };
        Assert.Empty(StartDay(game));
        Assert.False(game.GetProgress().IsFree);

        game.Lord = null;
        Assert.Equal([VictoryGoal.Kingdom], StartDay(game));
        // Every goal is celebrated only once.
        Assert.Empty(StartDay(game));
        Assert.Equal(VictoryGoal.Kingdom, Assert.Single(game.Chronicle.Triumphs).Goal);
    }

    [Fact]
    public void TheRichestTownHasToStayAheadForThreeNewYears()
    {
        GameState game = NewGame();
        foreach (Resource resource in Enum.GetValues<Resource>()) game.Stock[resource] = 0;
        game.Stock[Resource.Gold] = 100_000;
        Assert.Equal(100_000, game.GetProgress().Wealth);
        Assert.Empty(StartDay(game));
        Assert.Equal(1, game.GetProgress().RichYears);

        // A richer neighbour ends the row.
        game.Neighbors[0].Stock[Resource.Swords] = 10_000;
        Assert.Equal((game.Neighbors[0].Name, true), (game.GetProgress().Rival, game.GetProgress().RivalWealth >= 140_000));
        Assert.Empty(StartDay(game));
        Assert.Equal(0, game.GetProgress().RichYears);

        game.Neighbors[0].Stock[Resource.Swords] = 0;
        Assert.Empty(StartDay(game));
        Assert.Empty(StartDay(game));
        Assert.Equal([VictoryGoal.RichestTown], StartDay(game));
    }

    [Fact]
    public void PoorVillagesAreNeverTheRichest()
    {
        GameState game = NewGame();
        foreach (Resource resource in Enum.GetValues<Resource>()) game.Stock[resource] = 0;
        foreach (Neighbor village in game.Neighbors) village.Residents = 0;
        game.Stock[Resource.Gold] = GameState.WealthForRichest - 1;
        StartDay(game);
        Assert.Equal((0, null), (game.GetProgress().RichYears, game.GetProgress().Rival));
        game.Stock[Resource.Gold]++;
        StartDay(game);
        Assert.Equal(1, game.GetProgress().RichYears);
    }

    [Fact]
    public void TheRealmIsUnitedWhenEveryVillageIsBoundToYou()
    {
        GameState game = NewGame();
        List<Neighbor> villages = game.Neighbors.ToList();
        foreach (Neighbor village in villages.Take(3)) RealmBehavior.Adopt(game, village, 60);
        villages[3].Alliance = new Alliance();
        foreach (Neighbor village in villages.Skip(5)) village.Residents = 0;
        Assert.Equal([VictoryGoal.Kingdom], StartDay(game));
        Assert.Equal((4, 5), (game.GetProgress().Bound, game.GetProgress().Villages));

        villages[4].Alliance = new Alliance();
        game.AddKingdom(new Kingdom { CapitalId = villages[4].Id, Color = 0 });
        // An allied kingdom is still a foreign one.
        Assert.Equal((4, 1), (game.GetProgress().Bound, game.GetProgress().Kingdoms));
        Assert.Empty(StartDay(game));

        game.RemoveKingdom(game.Kingdoms[0]);
        Assert.Equal([VictoryGoal.UnitedRealm], StartDay(game));
    }

    [Fact]
    public void GoalsSurviveSavingAndOldGamesHaveNone()
    {
        GameState game = NewGame();
        game.Chronicle.Add(new Triumph(VictoryGoal.RichestTown, 7));
        game.RichYears = 3;
        string saved = SaveSerializer.Serialize(game);
        GameState loaded = SaveSerializer.Deserialize(saved);
        Assert.Equal(game.Chronicle.Triumphs, loaded.Chronicle.Triumphs);
        Assert.Equal(3, loaded.GetProgress().RichYears);
        Assert.Equal(saved, SaveSerializer.Serialize(loaded));

        JsonNode old = JsonNode.Parse(saved)!;
        old["Version"] = 27;
        JsonObject chronicle = old["Village"]!["Chronicle"]!.AsObject();
        chronicle.Remove("Triumphs");
        chronicle.Remove("RichYears");
        Assert.Empty(SaveSerializer.Deserialize(old.ToJsonString()).Chronicle.Triumphs);

        JsonNode twice = JsonNode.Parse(saved)!;
        JsonArray triumphs = twice["Village"]!["Chronicle"]!["Triumphs"]!.AsArray();
        triumphs.Add(triumphs[0]!.DeepClone());
        Assert.Throws<SaveFormatException>(() => SaveSerializer.Deserialize(twice.ToJsonString()));
    }
}
