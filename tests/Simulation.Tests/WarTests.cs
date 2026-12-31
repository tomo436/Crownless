using System.Text.Json.Nodes;
using Crownless.Simulation.Combat;
using Crownless.Simulation.Economy;
using Crownless.Simulation.Neighbors;
using Crownless.Simulation.Realms;
using Crownless.Simulation.Saving;
using Crownless.Simulation.Time;
using Crownless.Simulation.World;
using Xunit;
using static Crownless.Simulation.Tests.KingdomTests;

namespace Crownless.Simulation.Tests;

/// <summary>Wars between foreign kingdoms and the armies they send against each other.</summary>
public class WarTests
{
    /// <summary>Two kingdoms with one vassal each. The first one is much stronger.</summary>
    private static (GameState Game, Kingdom First, Kingdom Second) StartTwo(bool isAtWar = true)
    {
        (GameState game, Kingdom first, _, _) = KingdomTests.Start();
        List<Neighbor> free = game.Neighbors.Where(n => game.KingdomOf(n) is null).OrderBy(n => n.Id).ToList();
        var second = new Kingdom { CapitalId = free[0].Id, Color = 1 };
        game.AddKingdom(second);
        KingdomBehavior.Bind(second, free[1]);
        game.TruceTick = 0;
        if (isAtWar) WarBehavior.Declare(game, first, second);
        game.TakeNews();
        return (game, first, second);
    }

    private static void Weaken(GameState game, Kingdom kingdom)
    {
        foreach (Neighbor village in game.VassalsOf(kingdom).Append(game.FindNeighbor(kingdom.CapitalId)!)) village.WoundedFighters = 100;
    }

    private static void Fight(GameState game, March march)
    {
        while (!march.IsReturning) MarchBehavior.Update(game);
    }

    private static Neighbor VassalOf(GameState game, Kingdom kingdom) => game.VassalsOf(kingdom).First();

    private static string NameOf(GameState game, Kingdom kingdom) => game.FindNeighbor(kingdom.CapitalId)!.Name;

    [Fact]
    public void KingdomsEventuallyDeclareWar()
    {
        (GameState game, Kingdom first, Kingdom second) = StartTwo(isAtWar: false);
        for (int i = 0; i < 500 && game.Wars.Count == 0; i++) WarBehavior.StartDay(game);
        War war = Assert.Single(game.Wars);
        Assert.Same(war, game.WarOf(first));
        Assert.Same(war, game.WarOf(second));
        Assert.Same(second, game.EnemyOf(first));
        Assert.Contains(game.TakeNews(), n => n is WarDeclared);
    }

    [Fact]
    public void OnlyOneSidePlansAMarchPerDay()
    {
        (GameState game, Kingdom first, Kingdom second) = StartTwo();
        // Every village except the capitals is easy prey for both sides.
        foreach (Kingdom kingdom in game.Kingdoms)
            foreach (Neighbor vassal in game.VassalsOf(kingdom)) vassal.WoundedFighters = 100;
        game.FindNeighbor(second.CapitalId)!.Residents = game.FindNeighbor(first.CapitalId)!.Residents;
        WarBehavior.StartDay(game);
        Assert.Single(game.Kingdoms, k => k.March is not null);
        WarBehavior.StartDay(game);
        Assert.All(game.Kingdoms, k => Assert.NotNull(k.March));
    }

    [Theory]
    [InlineData("truce")]
    [InlineData("grace")]
    [InlineData("angry")]
    public void SometimesNobodyDeclaresWar(string reason)
    {
        (GameState game, Kingdom first, _) = StartTwo(isAtWar: false);
        if (reason == "truce") first.NextWarTick = 1000;
        if (reason == "grace") game.TruceTick = 1000;
        if (reason == "angry") first.IsAngry = true;
        for (int i = 0; i < 500; i++) WarBehavior.StartDay(game);
        Assert.Empty(game.Wars);
    }

    [Fact]
    public void AWeakKingdomDoesNotAttackAStrongOne()
    {
        (GameState game, Kingdom first, Kingdom second) = StartTwo(isAtWar: false);
        Weaken(game, first);
        for (int i = 0; i < 500 && game.Wars.Count == 0; i++) WarBehavior.StartDay(game);
        Assert.Equal(second.CapitalId, Assert.Single(game.Wars).Attacker.KingdomId);
    }

    [Fact]
    public void AVictoryTakesTheVillage()
    {
        (GameState game, Kingdom first, Kingdom second) = StartTwo();
        Neighbor target = VassalOf(game, second);
        Weaken(game, second);
        target.Stock[Resource.Gold] = 100;
        int gold = game.FindNeighbor(first.CapitalId)!.Stock[Resource.Gold];
        Fight(game, SetOff(game, first, target, isWar: true));

        Assert.Same(first, game.KingdomOf(target));
        Assert.Equal(30, target.Fealty!.Bond.Loyalty);
        Assert.Equal(gold + 20, game.FindNeighbor(first.CapitalId)!.Stock[Resource.Gold]);
        Assert.Contains(new WarVillageTaken(NameOf(game, first), target.Name, NameOf(game, second), IsBound: true), game.TakeNews());
        Assert.Equal(25, game.Wars[0].SideOf(second)!.Weariness);
    }

    [Fact]
    public void AKingdomWithoutVassalsOnlyFallsApartAfterTheWar()
    {
        (GameState game, _, Kingdom second) = StartTwo();
        KingdomBehavior.Release(game, VassalOf(game, second));
        KingdomBehavior.StartDay(game);
        Assert.Contains(second, game.Kingdoms);
        game.Wars[0].SideOf(second)!.Tire(100);
        // The first day brings peace, the second the end.
        KingdomBehavior.StartDay(game);
        KingdomBehavior.StartDay(game);
        Assert.Empty(game.Wars);
        Assert.DoesNotContain(second, game.Kingdoms);
    }

    [Fact]
    public void WithThreeVassalsTheDefeatedVillageIsFreed()
    {
        (GameState game, Kingdom first, Kingdom second) = StartTwo();
        foreach (Neighbor village in game.Neighbors.Where(n => game.KingdomOf(n) is null).Take(2).ToList()) KingdomBehavior.Bind(first, village);
        Assert.Equal(Kingdom.MaxVassals, game.VassalsOf(first).Count());
        Neighbor target = VassalOf(game, second);
        Weaken(game, second);
        Fight(game, SetOff(game, first, target, isWar: true));
        Assert.Null(game.KingdomOf(target));
        Assert.Contains(new WarVillageTaken(NameOf(game, first), target.Name, NameOf(game, second), IsBound: false), game.TakeNews());
    }

    [Fact]
    public void TakingTheCapitalEndsTheKingdom()
    {
        (GameState game, Kingdom first, Kingdom second) = StartTwo();
        Neighbor capital = game.FindNeighbor(second.CapitalId)!, vassal = VassalOf(game, second);
        Weaken(game, second);
        Fight(game, SetOff(game, first, capital, isWar: true));
        Assert.Same(first, game.KingdomOf(capital));
        Assert.Null(vassal.Fealty);
        Assert.Empty(game.Wars);
        Assert.Contains(new WarCapitalTaken(NameOf(game, first), capital.Name, IsBound: true), game.TakeNews());
    }

    [Fact]
    public void ADefeatTiresTheAttackerAndItsVassals()
    {
        (GameState game, Kingdom first, Kingdom second) = StartTwo();
        Neighbor target = VassalOf(game, second);
        March march = SetOff(game, first, target, isWar: true);
        target.Residents = 300;
        float loyalty = VassalOf(game, first).Fealty!.Bond.Loyalty;
        int size = march.Size;
        Fight(game, march);

        Assert.Same(second, game.KingdomOf(target));
        War war = Assert.Single(game.Wars);
        Assert.Equal(25, war.SideOf(first)!.Weariness);
        Assert.Equal(0, war.SideOf(second)!.Weariness);
        Assert.Equal(loyalty - 8, VassalOf(game, first).Fealty!.Bond.Loyalty);
        Assert.True(march.Size < size);
        Assert.Contains(new WarAttackRepelled(NameOf(game, first), target.Name), game.TakeNews());
    }

    [Fact]
    public void FightersAreMissingAtHomeUntilTheyReturn()
    {
        (GameState game, Kingdom first, Kingdom second) = StartTwo();
        Neighbor capital = game.FindNeighbor(first.CapitalId)!;
        int fighters = capital.Fighters;
        March march = SetOff(game, first, VassalOf(game, second), isWar: true);
        Assert.Equal(fighters - march.Contingents[0].Count, capital.Fighters);
        Assert.True(capital.AwayFighters > 0);
        while (first.March is not null) MarchBehavior.Update(game);
        Assert.Equal(0, capital.AwayFighters);
        Assert.All(game.Neighbors, n => Assert.Equal(0, n.AwayFighters));
    }

    [Fact]
    public void TheArmyWalksTileByTileAndTurnsBackWhenThereIsPeace()
    {
        (GameState game, Kingdom first, Kingdom second) = StartTwo();
        March march = SetOff(game, first, VassalOf(game, second), isWar: true);
        TilePos last = march.Tile;
        while (march.Step < 20)
        {
            MarchBehavior.Update(game);
            Assert.True(Fighting.Distance(last, march.Tile) <= 1);
            Assert.True(game.Map.IsWalkable(march.Tile));
            last = march.Tile;
        }
        int days = game.GetDaysLeft(march);
        Assert.InRange(days, 1, 15);
        foreach (WarSide side in new[] { game.Wars[0].Attacker, game.Wars[0].Defender }) side.Tire(100);
        WarBehavior.StartDay(game);
        MarchBehavior.Update(game);
        Assert.True(march.IsReturning);
        while (first.March is not null) MarchBehavior.Update(game);
        Assert.Same(second, game.KingdomOf(VassalOf(game, second)));
    }

    [Fact]
    public void AnArmyWalksAroundNewBuildings()
    {
        (GameState game, Kingdom first, Kingdom second) = StartTwo();
        March march = SetOff(game, first, VassalOf(game, second), isWar: true);
        TilePos blocked = march.Route[10];
        game.Map.SetOccupied([blocked], true);
        while (march.Step < 15) MarchBehavior.Update(game);
        Assert.DoesNotContain(blocked, march.Route.Take(march.Step + 1));
        Fight(game, march);
        Assert.Equal(0, game.Neighbors.Count(n => n.AwayFighters < 0));
    }

    [Fact]
    public void ALostVillageCallsItsPeopleHome()
    {
        (GameState game, Kingdom first, Kingdom second) = StartTwo();
        Neighbor vassal = VassalOf(game, first);
        March march = SetOff(game, first, VassalOf(game, second), isWar: true);
        Assert.Contains(march.Contingents, c => c.VillageId == vassal.Id);
        KingdomBehavior.Lose(game, vassal);
        Assert.Equal(0, vassal.AwayFighters);
        Assert.DoesNotContain(march.Contingents, c => c.VillageId == vassal.Id);
    }

    [Theory]
    [InlineData(100, 50, true)]
    [InlineData(100, 95, false)]
    public void WearinessEndsTheWar(float loser, float winner, bool isClear)
    {
        (GameState game, Kingdom first, Kingdom second) = StartTwo();
        War war = game.Wars[0];
        war.SideOf(first)!.Tire(loser);
        war.SideOf(second)!.Tire(winner);
        Stock treasury = game.FindNeighbor(first.CapitalId)!.Stock;
        treasury[Resource.Gold] = 100;
        WarBehavior.StartDay(game);
        Assert.Empty(game.Wars);
        Assert.Equal(isClear ? 70 : 100, treasury[Resource.Gold]);
        Assert.Equal(game.Date.Tick + GameDate.TicksPerYear, first.NextWarTick);
        Assert.Contains(new WarEnded(NameOf(game, second), NameOf(game, first), isClear), game.TakeNews());
    }

    [Fact]
    public void AKingdomAtWarLeavesYouAloneUnlessYouAttackIt()
    {
        (GameState game, Kingdom first, Kingdom second) = StartTwo();
        while (game.Residents.Count < 12) game.AddResident(StartingVillage.CreatePerson(game, game.Leader!.Tile));
        for (int i = 0; i < 60 && game.Wars.Count > 0; i++) KingdomBehavior.StartDay(game);
        Assert.Null(game.Envoy);
        Assert.Null(game.Invasion);

        (game, first, second) = StartTwo();
        while (game.Residents.Count < 12) game.AddResident(StartingVillage.CreatePerson(game, game.Leader!.Tile));
        KingdomBehavior.Provoke(game, game.FindNeighbor(second.CapitalId)!);
        first.March = null;
        for (int i = 0; i < 60 && game.Envoy is null && second.March is null; i++) KingdomBehavior.StartDay(game);
        Assert.True(game.Envoy is not null || second.March is not null);
    }

    [Fact]
    public void ALordWhoseArmyIsAwayDoesNotLoseYou()
    {
        (GameState game, Kingdom first, Kingdom second) = StartTwo();
        LordBehavior.Bind(game, first, TributeLevel.Low);
        SetOff(game, first, VassalOf(game, second), isWar: true);
        foreach (Neighbor village in game.VassalsOf(first).Append(game.FindNeighbor(first.CapitalId)!)) village.WoundedFighters = 100;
        LordBehavior.StartDay(game);
        Assert.NotNull(game.Lord);
        // Against you the lord calls the army back.
        Assert.True(game.TryRevolt());
        Assert.Null(first.March);
    }

    [Fact]
    public void ASavedWarGoesOnTheSame()
    {
        (GameState game, Kingdom first, Kingdom second) = StartTwo();
        March march = SetOff(game, first, VassalOf(game, second), isWar: true);
        while (march.Step < 5) MarchBehavior.Update(game);
        string save = SaveSerializer.Serialize(game);
        GameState copy = SaveSerializer.Deserialize(save);
        Assert.Equal(save, SaveSerializer.Serialize(copy));
        for (int i = 0; i < 700; i++)
        {
            game.Advance();
            copy.Advance();
        }
        Assert.Equal(SaveSerializer.Serialize(game), SaveSerializer.Serialize(copy));
    }

    [Fact]
    public void ArmiesFromOlderSavesGoHome()
    {
        (GameState game, _, _) = StartTwo(isAtWar: false);
        JsonNode save = JsonNode.Parse(SaveSerializer.Serialize(game))!;
        save["Version"] = 22;
        save["Village"]!.AsObject().Remove("Wars");
        foreach (JsonNode? kingdom in save["Village"]!["Kingdoms"]!.AsArray())
        {
            kingdom!.AsObject().Remove("NextWarTick");
            kingdom["March"] = JsonNode.Parse("""{"VillageId":1,"ArrivesTick":500}""");
        }
        GameState old = SaveSerializer.Deserialize(save.ToJsonString());
        Assert.All(old.Kingdoms, k => Assert.Null(k.March));
        Assert.Empty(old.Wars);
    }

    [Theory]
    [InlineData("""{"Attacker":null,"Defender":null,"StartTick":0}""")]
    [InlineData("""{"Attacker":{"KingdomId":99,"Weariness":0,"NextMarchTick":0},"Defender":{"KingdomId":98,"Weariness":0,"NextMarchTick":0},"StartTick":0}""")]
    public void BrokenWarsAreRejected(string war)
    {
        (GameState game, _, _) = StartTwo(isAtWar: false);
        JsonNode save = JsonNode.Parse(SaveSerializer.Serialize(game))!;
        save["Village"]!["Wars"] = new JsonArray(JsonNode.Parse(war));
        Assert.Throws<SaveFormatException>(() => SaveSerializer.Deserialize(save.ToJsonString()));
    }

    [Theory]
    [InlineData("VillageId", 99)]
    [InlineData("Step", 100000)]
    [InlineData("Route", null)]
    public void BrokenArmiesAreRejected(string field, int? value)
    {
        (GameState game, Kingdom first, Kingdom second) = StartTwo();
        SetOff(game, first, VassalOf(game, second), isWar: true);
        JsonNode save = JsonNode.Parse(SaveSerializer.Serialize(game))!;
        save["Village"]!["Kingdoms"]![0]!["March"]![field] = value;
        Assert.Throws<SaveFormatException>(() => SaveSerializer.Deserialize(save.ToJsonString()));
    }
}
