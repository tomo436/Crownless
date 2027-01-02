using System.Text.Json.Nodes;
using Crownless.Simulation.Saving;
using Crownless.Simulation.World;
using Xunit;

namespace Crownless.Simulation.Tests;

public class SaveTests
{
    private static readonly GameState Game = CreateGame();
    private static readonly string Saved = SaveSerializer.Serialize(Game);

    [Fact]
    public void LoadedGameEqualsSavedGame()
    {
        GameState loaded = SaveSerializer.Deserialize(Saved);

        Assert.Equal(Game.Date, loaded.Date);
        Assert.Equal((Game.Map.Seed, Game.Map.Width, Game.Map.Height, Game.Map.Start),
            (loaded.Map.Seed, loaded.Map.Width, loaded.Map.Height, loaded.Map.Start));
        for (int y = 0; y < Game.Map.Height; y++)
        {
            for (int x = 0; x < Game.Map.Width; x++)
            {
                Assert.Equal(Game.Map.GetTerrain(x, y), loaded.Map.GetTerrain(x, y));
                Assert.Equal(Game.Map.HasTree(x, y), loaded.Map.HasTree(x, y));
            }
        }
        Assert.Equal(Saved, SaveSerializer.Serialize(loaded));
    }

    [Fact]
    public void LoadedGameContinuesLikeTheOriginal()
    {
        GameState original = CreateGame(), loaded = SaveSerializer.Deserialize(Saved);
        for (int i = 0; i < 5000; i++)
        {
            original.Advance();
            loaded.Advance();
        }
        Assert.Equal(SaveSerializer.Serialize(original), SaveSerializer.Serialize(loaded));
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("[1, 2]")]
    [InlineData("not a save game")]
    public void RejectsForeignText(string text) =>
        Assert.Throws<SaveFormatException>(() => SaveSerializer.Deserialize(text));

    [Fact]
    public void RejectsCutOffFile() =>
        Assert.Throws<SaveFormatException>(() => SaveSerializer.Deserialize(Saved[..(Saved.Length / 2)]));

    [Fact]
    public void RejectsNewerVersion()
    {
        var e = Assert.Throws<SaveFormatException>(() => Load(save => save["Version"] = SaveSerializer.CurrentVersion + 1));
        Assert.Contains("newer version", e.Message);
    }

    [Fact]
    public void RejectsInvalidValues()
    {
        Assert.Throws<SaveFormatException>(() => Load(save => save["Tick"] = -5));
        Assert.Throws<SaveFormatException>(() => Load(save => save["Map"]!["Width"] = 257));
        Assert.Throws<SaveFormatException>(() => Load(save => save["Map"]!["Width"] = 255));
        Assert.Throws<SaveFormatException>(() => Load(save => save["Map"]!["Height"] = int.MaxValue));
        Assert.Throws<SaveFormatException>(() => Load(save => save["Map"]!["StartX"] = -1));
        Assert.Throws<SaveFormatException>(() => Load(save => save["Map"]!["Tiles"] = "!!!"));
        Assert.Throws<SaveFormatException>(() => Load(save => save["Map"]!["Tiles"] = "AAAA"));
        Assert.Throws<SaveFormatException>(() => Load(save => save["Map"]!["Tiles"] = null));
    }

    [Fact]
    public void RejectsInvalidVillage()
    {
        Assert.Throws<SaveFormatException>(() => Load(save => save["Village"] = null));
        Assert.Throws<SaveFormatException>(() => Load(save => save["Village"]!["Stock"]![0] = -1));
        Assert.Throws<SaveFormatException>(() => Load(save => save["Village"]!["NextResidentId"] = 1));
        Assert.Throws<SaveFormatException>(() => Load(save => save["Village"]!["NextStructureId"] = 1));
        Assert.Throws<SaveFormatException>(() => Load(save => save["Village"]!["Stock"] = new JsonArray(1, 2)));
        Assert.Throws<SaveFormatException>(() => Load(save => save["Village"]!["Structures"]![0]!["WorkDone"] = 99999));
        Assert.Throws<SaveFormatException>(() => Load(save => save["Village"]!["Structures"]![0]!["Fields"] = new JsonArray(1)));
        Assert.Throws<SaveFormatException>(() => Load(save => save["Village"]!["Structures"]![0]!["X"] = 9999));
        Assert.Throws<SaveFormatException>(() => Load(save => save["Village"]!["Structures"]![0]!["Kind"] = 200));
        Assert.Throws<SaveFormatException>(() => Load(save => save["Village"]!["Residents"]![0]!["Name"] = null));
        Assert.Throws<SaveFormatException>(() => Load(save => save["Village"]!["Residents"]![0]!["X"] = 0));
        Assert.Throws<SaveFormatException>(() => Load(save => save["Village"]!["Residents"]![0]!["Health"] = 101));
        Assert.Throws<SaveFormatException>(() => Load(save => save["Village"]!["Residents"]![0]!["Path"] = new JsonArray(1)));
    }

    [Fact]
    public void SaveFromVersionOneGetsAVillage()
    {
        // Version 1 only knew map and time.
        GameState old = Load(save =>
        {
            save["Version"] = 1;
            save.AsObject().Remove("Village");
            save["Map"]!["Tiles"] = JsonNode.Parse(SaveSerializer.Serialize(
                new GameState(WorldGenerator.Generate(42), default, new GameRandom(0))))!["Map"]!["Tiles"]!.DeepClone();
        });
        Assert.Equal(Game.Date, old.Date);
        Assert.Equal(4, old.Residents.Count);
        Assert.NotEmpty(old.Map.Structures);
    }

    [Fact]
    public void SaveFromVersionTwoKeepsFoodAndGetsFields()
    {
        // Version 2 only knew meals and finished buildings without numbers, including farms without fields.
        GameState fresh = GameState.NewGame(WorldGenerator.Generate(42));
        JsonNode save = JsonNode.Parse(SaveSerializer.Serialize(fresh))!;
        JsonObject village = save["Village"]!.AsObject();
        save["Version"] = 2;
        foreach (string name in new[] { "Stock", "FuelTicks", "NextStructureId" }) village.Remove(name);
        village["Food"] = 33;
        JsonArray structures = village["Structures"]!.AsArray();
        foreach (JsonNode? s in structures)
        {
            foreach (string name in new[] { "Id", "Priority", "WorkDone", "Fields" }) s!.AsObject().Remove(name);
        }
        structures.Add(new JsonObject { ["Kind"] = 4, ["X"] = fresh.Map.Start.X + 6, ["Y"] = fresh.Map.Start.Y - 2 });
        foreach (JsonNode? r in village["Residents"]!.AsArray())
        {
            foreach (string name in new[] { "EmployerId", "Task", "Carrying" }) r!.AsObject().Remove(name);
        }

        GameState old = SaveSerializer.Deserialize(save.ToJsonString());
        Assert.Equal(33, old.Stock.Food);
        Assert.Equal(4, old.Residents.Count);
        Structure farm = old.Map.Structures.Single(s => s.Kind == StructureKind.Farmhouse);
        Assert.True(farm.IsBuilt);
        Assert.All(farm.FieldTiles, t => Assert.Equal(Terrain.Field, old.Map.GetTerrain(t.X, t.Y)));
        for (int i = 0; i < 2000; i++) old.Advance();
        SaveSerializer.Deserialize(SaveSerializer.Serialize(old));
    }

    [Fact]
    public void SaveFromVersionThreeGetsReputationAndCharisma()
    {
        GameState old = Load(save =>
        {
            save["Version"] = 3;
            JsonObject village = save["Village"]!.AsObject();
            foreach (string name in new[] { "Reputation", "TalkPartnerId", "Strangers", "Promises" }) village.Remove(name);
            foreach (JsonNode? r in village["Residents"]!.AsArray()) r!.AsObject().Remove("Charisma");
        });
        Assert.Equal(50, old.Reputation);
        Assert.Empty(old.Strangers);
        Assert.All(old.Residents, r => Assert.Equal(5, r.Charisma));
        Assert.Equal(Game.Stock.Food, old.Stock.Food);
    }

    [Fact]
    public void RejectsInvalidStrangers()
    {
        Assert.NotEmpty(Game.Strangers);
        Assert.Throws<SaveFormatException>(() => Load(save => save["Village"]!["Strangers"] = null));
        Assert.Throws<SaveFormatException>(() => Load(save => save["Village"]!["Reputation"] = 101));
        Assert.Throws<SaveFormatException>(() => Load(save => save["Village"]!["Promises"] = new JsonArray((JsonNode?)null)));
        Assert.Throws<SaveFormatException>(() => Load(save => save["Village"]!["Strangers"]![0]!["Person"] = null));
        Assert.Throws<SaveFormatException>(() => Load(save => save["Village"]!["Strangers"]![0]!["Wish"] = 99));
        Assert.Throws<SaveFormatException>(() => Load(save => save["Village"]!["Strangers"]![0]!["Person"]!["Id"] = 1));
    }

    [Fact]
    public void SaveFromVersionFourGetsAChronicle()
    {
        GameState old = Load(save =>
        {
            save["Version"] = 4;
            foreach (string name in new[] { "SuccessorId", "Chronicle" }) save["Village"]!.AsObject().Remove(name);
        });
        Assert.Null(old.Successor);
        Assert.Equal(Game.Residents.Count, old.Chronicle.MostResidents);
        Assert.Equal(Game.Strangers.Count, old.Strangers.Count);
    }

    [Fact]
    public void OnlyMenLiveInSavesFromVersionFive()
    {
        GameState old = Load(save =>
        {
            save["Version"] = 5;
            foreach (JsonNode? resident in save["Village"]!["Residents"]!.AsArray()) resident!.AsObject().Remove("IsFemale");
        });
        Assert.All(old.Residents, r => Assert.False(r.IsFemale));
        Assert.Equal(Game.Residents.Select(r => r.Name), old.Residents.Select(r => r.Name));
    }

    [Fact]
    public void WomenSurviveSaving() =>
        Assert.Equal(Game.People.Select(r => r.IsFemale), Load(_ => { }).People.Select(r => r.IsFemale));

    [Fact]
    public void SaveFromVersionSixGetsDepositsAroundTheVillage()
    {
        GameState withoutDeposits = SaveSerializer.Deserialize(Saved);
        foreach (TilePos tile in MiningTests.Deposits(Game.Map)) withoutDeposits.Map.SetDeposit(tile, Deposit.None);
        JsonNode save = JsonNode.Parse(SaveSerializer.Serialize(withoutDeposits))!;
        save["Version"] = 6;
        var stock = save["Village"]!["Stock"]!.AsArray();
        while (stock.Count > 5) stock.RemoveAt(5);
        foreach (JsonNode? structure in save["Village"]!["Structures"]!.AsArray()) structure!.AsObject().Remove("Product");
        foreach (JsonNode? resident in save["Village"]!["Residents"]!.AsArray()) resident!.AsObject().Remove("ToolUses");
        GameState old = SaveSerializer.Deserialize(save.ToJsonString());
        Assert.Equal(Game.Stock.Food, old.Stock.Food);
        Assert.Equal(0, old.Stock[Economy.Resource.Iron]);
        Assert.NotEmpty(MiningTests.Deposits(old.Map));
        Assert.All(MiningTests.Deposits(old.Map), t => Assert.Null(old.Map.FindStructureAt(t)));
        MiningTests.BuildAtDeposit(old, StructureKind.Mine);
    }

    [Fact]
    public void SaveFromVersionSevenHasNoAnimalsAndNoWounded()
    {
        GameState old = Load(save =>
        {
            save["Version"] = 7;
            save["Village"]!.AsObject().Remove("Animals");
            save["Village"]!.AsObject().Remove("NextAnimalId");
            foreach (JsonNode? resident in save["Village"]!["Residents"]!.AsArray()) resident!.AsObject().Remove("IsWounded");
        });
        Assert.Empty(old.Animals);
        Assert.All(old.Residents, r => Assert.False(r.IsWounded));
        for (int i = 0; i < 9000; i++) old.Advance();
    }

    [Fact]
    public void SaveFromVersionTenHasNoBandits()
    {
        GameState old = Load(save =>
        {
            save["Version"] = 10;
            foreach (string name in new[] { "Bandits", "Camp", "NextCampTick" }) save["Village"]!.AsObject().Remove(name);
        });
        Assert.Null(old.Camp);
        Assert.Empty(old.Bandits);
    }

    [Fact]
    public void SaveFromVersionNineHasNoSoldiers()
    {
        GameState old = Load(save =>
        {
            save["Version"] = 9;
            foreach (JsonNode? squad in save["Village"]!["Squads"]!.AsArray()) squad!.AsObject().Remove("IsProfessional");
            foreach (JsonNode? resident in save["Village"]!["Residents"]!.AsArray())
            {
                resident!.AsObject().Remove("Soldier");
                resident.AsObject().Remove("Training");
            }
        });
        Assert.All(old.Residents, r => Assert.Equal(Combat.SoldierKind.None, r.Soldier));
    }

    [Fact]
    public void SaveFromVersionEightHasNoSquads()
    {
        GameState old = Load(save =>
        {
            save["Version"] = 8;
            save["Village"]!.AsObject().Remove("Squads");
            foreach (JsonNode? resident in save["Village"]!["Residents"]!.AsArray()) resident!.AsObject().Remove("Leadership");
            foreach (JsonNode? stranger in save["Village"]!["Strangers"]!.AsArray()) stranger!["Person"]!.AsObject().Remove("Leadership");
        });
        Assert.Empty(old.Squads);
        Assert.All(old.People, r => Assert.Equal((5, 0), (r.Leadership, r.SquadId)));
    }

    [Fact]
    public void RejectsTwoLeaders() =>
        Assert.Throws<SaveFormatException>(() => Load(save => save["Village"]!["Residents"]![1]!["IsLeader"] = true));

    private static GameState Load(Action<JsonNode> change)
    {
        JsonNode save = JsonNode.Parse(Saved)!;
        change(save);
        return SaveSerializer.Deserialize(save.ToJsonString());
    }

    private static GameState CreateGame()
    {
        var game = GameState.NewGame(WorldGenerator.Generate(42));
        new Player(game, StructureKind.Farmhouse, StructureKind.Woodcutter, StructureKind.CharcoalKiln).Play(1234);
        Assert.Contains(game.Residents, r => r.EmployerId is not null);
        return game;
    }
}
