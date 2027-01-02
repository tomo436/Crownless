using System.Text.Json.Nodes;
using Crownless.Simulation.Combat;
using Crownless.Simulation.Economy;
using Crownless.Simulation.Neighbors;
using Crownless.Simulation.People;
using Crownless.Simulation.Realms;
using Crownless.Simulation.Saving;
using Crownless.Simulation.Time;
using Crownless.Simulation.World;
using Xunit;

namespace Crownless.Simulation.Tests;

/// <summary>Emigrants, resettled ruins and your own daughter villages.</summary>
public class SettlerTests
{
    private const int DaysPerYear = 40;

    private static readonly Lazy<string> World = new(() => SaveSerializer.Serialize(GameState.NewGame(42)));

    /// <summary>Found once for all tests, because the search takes time.</summary>
    private static readonly Lazy<TilePos> Site = new(() =>
    {
        GameState game = Start();
        for (int dy = -80; dy <= 80; dy += 5)
        {
            for (int dx = -80; dx <= 80; dx += 5)
            {
                var center = new TilePos(game.Map.Start.X + dx, game.Map.Start.Y + dy);
                if (game.CheckSite(center) == SettleProblem.None && game.PlanSettlement(center) is { Days: <= 4 }) return center;
            }
        }
        throw new InvalidOperationException("There is no room for a village.");
    });

    /// <summary>A rich village in the spring of the second year.</summary>
    private static GameState Start(int residents = 20, int day = DaysPerYear + 1)
    {
        JsonNode save = JsonNode.Parse(World.Value)!;
        save["Tick"] = day * GameDate.TicksPerDay;
        GameState game = SaveSerializer.Deserialize(save.ToJsonString());
        foreach (Resource resource in new[] { Resource.Bread, Resource.Meat, Resource.Wood, Resource.Coal, Resource.Gold }) game.Stock[resource] = 1000;
        while (game.Residents.Count < residents) game.AddResident(StartingVillage.CreatePerson(game, game.Leader!.Tile));
        game.TakeNews();
        return game;
    }

    private static SettlementPlan Plan(GameState game) => game.PlanSettlement(Site.Value)!;

    private static Neighbor Abandon(Neighbor village)
    {
        village.Residents = 0;
        return village;
    }

    /// <summary>The nearest village is crowded and satisfied, all others are too small.</summary>
    private static Neighbor Crowd(GameState game)
    {
        foreach (Neighbor village in game.Neighbors) village.Residents = Math.Min(village.Residents, 10);
        Neighbor home = game.Neighbors.OrderBy(n => (game.GetTravelDays(n), n.Id)).First();
        home.HouseCount = home.Plots.Count;
        home.Residents = Math.Min(Neighbor.MaxResidents, home.Plots.Count * Neighbor.ResidentsPerHouse);
        home.Mood = 80;
        home.Stock[Resource.Bread] = 5000;
        return home;
    }

    /// <summary>Draws the daily chance until someone sets out.</summary>
    private static Settlers? WaitForEmigrants(GameState game)
    {
        for (int i = 0; i < 1000 && game.Settlers.Count == 0; i++) SettlerBehavior.StartDay(game);
        return game.Settlers.SingleOrDefault();
    }

    private static void Arrive(GameState game)
    {
        for (int i = 0; i < 50_000 && game.Settlers.Count > 0; i++) SettlerBehavior.Update(game);
        Assert.Empty(game.Settlers);
    }

    [Fact]
    public void YourSettlersFoundALoyalVassal()
    {
        GameState game = Start();
        int villages = game.Neighbors.Count;
        SettlementPlan plan = Plan(game);
        IReadOnlyList<Goods> supplies = game.GetSettlerSupplies(plan, 10);
        Assert.Equal(SettleProblem.None, game.SendSettlers(plan, 10));

        Assert.Equal(10, game.Residents.Count);
        foreach (Goods goods in supplies) Assert.Equal(1000 - goods.Amount, game.Stock[goods.Resource]);
        Assert.Equal(villages, game.Neighbors.Count);
        Assert.Equal(plan.Days, game.GetDaysLeft(game.Settlers[0]));

        Arrive(game);
        Neighbor village = game.Neighbors[^1];
        Assert.Equal(villages + 1, game.Neighbors.Count);
        Assert.Equal((Site.Value, 10, 2), (village.Center, village.Residents, village.HouseCount));
        Assert.Equal(80, village.Vassalage!.Loyalty);
        Assert.Equal((TributeLevel.None, TributeLevel.None, TributeLevel.None), (village.Vassalage.Gold, village.Vassalage.Goods, village.Vassalage.Troops));
        Assert.NotNull(village.LastVisit);
        Assert.NotNull(game.Realm);
        foreach (Goods goods in supplies) Assert.Equal(goods.Amount, village.Stock[goods.Resource]);
        Assert.Contains(game.TakeNews(), n => n is DaughterFounded { IsRuin: false } founded && founded.Village == village.Name);
        Assert.All(WorldMap.GetArea(village.Center), t => Assert.False(game.Map.IsWalkable(t)));
    }

    [Fact]
    public void TheJourneyTakesAsLongAsPlanned()
    {
        GameState game = Start();
        SettlementPlan plan = Plan(game);
        game.SendSettlers(plan, 8);
        long start = game.Date.Tick;
        while (game.Settlers.Count > 0 && game.Date.Tick < start + 20 * GameDate.TicksPerDay) game.Advance();
        Assert.InRange((game.Date.Tick - start) / (double)GameDate.TicksPerDay, plan.Days - 1, plan.Days + 1);
        Assert.NotNull(game.Neighbors[^1].Vassalage);
    }

    [Fact]
    public void ADaughterVillageSurvivesItsFirstWinter()
    {
        GameState game = Start();
        game.SendSettlers(Plan(game), 8);
        Arrive(game);
        Neighbor village = game.Neighbors[^1];
        for (int i = 0; i < DaysPerYear * GameDate.TicksPerDay; i++) game.Advance();
        Assert.True(village.Residents >= 8, $"{village.Residents} people are left.");
    }

    [Fact]
    public void ImportantPeopleStayAtHome()
    {
        GameState game = Start();
        Resident successor = game.Residents.First(r => !r.IsLeader);
        game.NameSuccessor(successor);
        Resident soldier = game.Residents.First(r => !r.IsLeader && r != successor);
        soldier.Soldier = SoldierKind.Swordsman;
        Resident leader = game.Leader!;
        Assert.Equal(SettleProblem.None, game.SendSettlers(Plan(game), 15));
        Assert.Equal(5, game.Residents.Count);
        Assert.All(new[] { leader, successor, soldier }, r => Assert.Contains(r, game.Residents));
    }

    [Theory]
    [InlineData(Resource.Wood, SettleProblem.NotEnoughWood)]
    [InlineData(Resource.Coal, SettleProblem.NotEnoughCoal)]
    [InlineData(Resource.Bread, SettleProblem.NotEnoughFood)]
    public void WithoutSuppliesNobodySetsOut(Resource resource, SettleProblem expected)
    {
        GameState game = Start();
        SettlementPlan plan = Plan(game);
        game.Stock[resource] = 5;
        if (resource == Resource.Bread) game.Stock[Resource.Meat] = 0;
        Assert.Equal(expected, game.SendSettlers(plan, 8));
        Assert.Equal((20, 5), (game.Residents.Count, game.Stock[resource]));
        Assert.Empty(game.Settlers);
    }

    [Theory]
    [InlineData(DaysPerYear + 26, SettleProblem.TooLate)]
    [InlineData(DaysPerYear + 32, SettleProblem.Winter)]
    public void NobodySetsOutLateInTheYear(int day, SettleProblem expected)
    {
        GameState game = Start(day: day);
        Assert.Equal(expected, game.CheckSettlers(Plan(game), 8));
    }

    [Fact]
    public void SomeoneHasToStayAndOnlyOneGroupIsOnTheRoad()
    {
        Assert.Equal(SettleProblem.TooFewPeople, Check(residents: 12));
        GameState game = Start(residents: 40);
        SettlementPlan plan = Plan(game);
        game.SendSettlers(plan, 8);
        Assert.Equal(SettleProblem.AlreadyOnTheRoad, game.CheckSettlers(plan, 8));
        Assert.Equal(SettleProblem.AlreadyOnTheRoad, game.CheckNewVillage());
        Assert.Throws<ArgumentOutOfRangeException>(() => game.CheckSettlers(plan, Settlers.MaxCount + 1));

        static SettleProblem Check(int residents)
        {
            GameState game = Start(residents);
            return game.CheckSettlers(Plan(game), 8);
        }
    }

    [Fact]
    public void UnsuitablePlacesAreRejected()
    {
        GameState game = Start();
        Neighbor village = game.Neighbors[0];
        Assert.Equal(SettleProblem.TooCloseToHome, game.CheckSite(new TilePos(game.Map.Start.X + 30, game.Map.Start.Y)));
        Assert.Equal(SettleProblem.TooCloseToVillage, game.CheckSite(new TilePos(village.Center.X + 20, village.Center.Y)));
        Assert.Equal(SettleProblem.NoRoom, game.CheckSite(new TilePos(-500, -500)));
        Assert.Null(game.PlanSettlement(new TilePos(-500, -500)));
        Assert.Null(game.PlanSettlement(village));
    }

    [Fact]
    public void PlanningDoesNotChangeTheGame()
    {
        GameState game = Start();
        string before = SaveSerializer.Serialize(game);
        SettlementPlan plan = Plan(game);
        game.CheckSettlers(plan, 8);
        game.GetSettlerSupplies(plan, 8);
        Assert.Equal(before, SaveSerializer.Serialize(game));
    }

    [Fact]
    public void NobodyBuildsWhereSettlersAreHeading()
    {
        GameState game = Start();
        game.SendSettlers(Plan(game), 8);
        Assert.Equal(PlacementResult.ForeignLand, game.CheckPlacement(StructureKind.Hut, new TilePos(Site.Value.X + 5, Site.Value.Y)));
        Assert.Equal(SettleProblem.TooCloseToVillage, game.CheckSite(Site.Value));
    }

    [Fact]
    public void SettlersWaitUntilTheGroundIsClear()
    {
        GameState game = Start();
        game.SendSettlers(Plan(game), 8);
        Resident visitor = game.Residents.First(r => !r.IsLeader);
        visitor.Path.Clear();
        visitor.Tile = Site.Value;
        for (int i = 0; i < 10 * GameDate.TicksPerDay; i++) SettlerBehavior.Update(game);
        Assert.Single(game.Settlers);
        visitor.Tile = game.Leader!.Tile;
        SettlerBehavior.Update(game);
        Assert.Empty(game.Settlers);
    }

    [Fact]
    public void YourSettlersResettleARuin()
    {
        GameState game = Start();
        Neighbor ruin = Abandon(game.Neighbors.OrderBy(n => (game.GetTravelDays(n), n.Id)).First());
        (int villages, string name) = (game.Neighbors.Count, ruin.Name);
        ruin.HouseCount = 1;
        ruin.Relation = 5;
        SettlementPlan plan = game.PlanSettlement(ruin)!;
        Assert.Equal(SettleProblem.None, game.SendSettlers(plan, 12));
        Assert.Null(game.PlanSettlement(ruin));
        Arrive(game);

        Assert.Equal((villages, name), (game.Neighbors.Count, ruin.Name));
        Assert.Equal((12, 3), (ruin.Residents, ruin.HouseCount));
        Assert.True(ruin.Relation > Neighbor.StartingRelation);
        Assert.Equal(80, ruin.Vassalage!.Loyalty);
        Assert.Contains(game.TakeNews(), n => n is DaughterFounded { IsRuin: true });
        Assert.All(ruin.Plots.Take(3).SelectMany(WorldMap.GetArea), t => Assert.False(game.Map.IsWalkable(t)));
    }

    [Fact]
    public void ACrowdedVillageFoundsAnotherOne()
    {
        GameState game = Start();
        Neighbor home = Crowd(game);
        (int residents, int bread, int villages) = (home.Residents, home.Stock[Resource.Bread], game.Neighbors.Count);
        Settlers settlers = WaitForEmigrants(game)!;
        Assert.Equal(residents - settlers.Count, home.Residents);
        Assert.Equal(bread - settlers.Supplies[Resource.Bread], home.Stock[Resource.Bread]);
        Assert.Contains(game.TakeNews(), n => n is SettlersLeft { Ruin: null } left && left.Home == home.Name);

        Arrive(game);
        Neighbor village = game.Neighbors[^1];
        Assert.Equal(villages + 1, game.Neighbors.Count);
        Assert.Equal(settlers.Count, village.Residents);
        Assert.True(village.Vassalage is null && village.Fealty is null);
        Assert.Equal(game.Neighbors.Count, game.Neighbors.Select(n => n.Name).Distinct().Count());
        Assert.Contains(game.TakeNews(), n => n is VillageFounded { Lord: null, IsRuin: false } founded && founded.Village == village.Name);
    }

    [Theory]
    [InlineData("small")]
    [InlineData("unhappy")]
    [InlineData("hungry")]
    [InlineData("battle")]
    [InlineData("autumn")]
    [InlineData("first year")]
    [InlineData("on the road")]
    public void SometimesNobodyEmigrates(string reason)
    {
        GameState game = Start(day: reason == "autumn" ? DaysPerYear + 22 : reason == "first year" ? 5 : DaysPerYear + 1);
        Neighbor home = Crowd(game);
        if (reason == "small") home.Residents /= 2;
        if (reason == "unhappy") home.Mood = 50;
        if (reason == "hungry") foreach (Goods goods in home.Stock.Contents.ToList()) home.Stock[goods.Resource] = 0;
        if (reason == "battle") home.Battle = new Battle { CampaignId = 1, Defenders = 3 };
        int expected = 0;
        if (reason == "on the road")
        {
            WaitForEmigrants(game);
            Crowd(game);
            expected = 1;
        }
        for (int i = 0; i < 1000; i++) SettlerBehavior.StartDay(game);
        Assert.Equal(expected, game.Settlers.Count);
    }

    [Fact]
    public void EmigrantsPreferARuin()
    {
        GameState game = Start();
        Neighbor home = Crowd(game);
        Neighbor ruin = Abandon(game.Neighbors.Where(n => n != home).OrderBy(n => (NeighborTrade.Distance(n, home), n.Id)).First());
        Settlers settlers = WaitForEmigrants(game)!;
        Assert.Equal(ruin.Id, settlers.RuinId);
        Assert.Contains(game.TakeNews(), n => n is SettlersLeft left && left.Ruin == ruin.Name);
        Arrive(game);
        Assert.False(ruin.IsAbandoned);
        Assert.Contains(game.TakeNews(), n => n is VillageFounded { IsRuin: true });
    }

    [Fact]
    public void ThereIsALimitToTheNumberOfVillages()
    {
        GameState game = Start();
        Crowd(game);
        // Emigrants leave some room for your own villages.
        while (game.Neighbors.Count < 8) AddFarVillage(game);
        for (int i = 0; i < 1000; i++) SettlerBehavior.StartDay(game);
        Assert.Empty(game.Settlers);
        Assert.Equal(SettleProblem.None, game.CheckNewVillage());
        while (game.Neighbors.Count < SettlerBehavior.MaxVillages) AddFarVillage(game);
        Assert.Equal(SettleProblem.TooManyVillages, game.CheckNewVillage());
        Assert.Equal(SettleProblem.TooManyVillages, game.CheckSite(Site.Value));

        // Only the number counts here, not the place.
        static void AddFarVillage(GameState game) => game.AddNeighbor(new Neighbor
        {
            Id = game.Neighbors.Count + 1, Name = $"Village {game.Neighbors.Count}", Biome = Biome.Grassland, Center = game.Neighbors[0].Center, Plots = game.Neighbors[0].Plots, HouseCount = 1, Residents = 5,
        });
    }

    [Fact]
    public void AVassalsDaughterVillageHasTheSameLord()
    {
        GameState game = Start();
        Neighbor home = Crowd(game);
        Neighbor capital = game.Neighbors.First(n => n != home);
        var kingdom = new Kingdom { CapitalId = capital.Id, Color = 0 };
        game.AddKingdom(kingdom);
        KingdomBehavior.Bind(kingdom, home);
        WaitForEmigrants(game);
        Arrive(game);
        Assert.Same(kingdom, game.KingdomOf(game.Neighbors[^1]));
        Assert.Contains(game.TakeNews(), n => n is VillageFounded founded && founded.Lord == capital.Name);
    }

    [Fact]
    public void YourVassalsDaughterVillageIsYoursToo()
    {
        GameState game = Start();
        Neighbor home = Crowd(game);
        RealmBehavior.Adopt(game, home, 70);
        WaitForEmigrants(game);
        Arrive(game);
        Assert.Equal(2, game.Vassals.Count());
    }

    [Fact]
    public void SettlersSurviveSavingAndLoading()
    {
        GameState game = Start();
        game.SendSettlers(Plan(game), 9);
        Neighbor home = Crowd(game);
        Abandon(game.Neighbors.Where(n => n != home).OrderBy(n => (NeighborTrade.Distance(n, home), n.Id)).First());
        for (int i = 0; i < 1000 && game.Settlers.Count < 2; i++) SettlerBehavior.StartDay(game);
        for (int i = 0; i < 200; i++) game.Advance();
        string text = SaveSerializer.Serialize(game);
        GameState loaded = SaveSerializer.Deserialize(text);
        Assert.Equal(2, loaded.Settlers.Count);
        Assert.Equal(text, SaveSerializer.Serialize(loaded));
        for (int i = 0; i < 10 * GameDate.TicksPerDay; i++)
        {
            game.Advance();
            loaded.Advance();
        }
        Assert.Empty(loaded.Settlers);
        Assert.Equal(SaveSerializer.Serialize(game), SaveSerializer.Serialize(loaded));
    }

    [Fact]
    public void OldSaveGamesHaveNoSettlers()
    {
        JsonNode save = JsonNode.Parse(SaveSerializer.Serialize(Start()))!;
        save["Version"] = 24;
        save["Village"]!.AsObject().Remove("Settlers");
        Assert.Empty(SaveSerializer.Deserialize(save.ToJsonString()).Settlers);
    }

    [Theory]
    [InlineData("HomeId", 99)]
    [InlineData("Count", 0)]
    [InlineData("RuinId", 1)]
    [InlineData("Step", 100000)]
    public void InvalidSettlersAreRejected(string property, int value)
    {
        GameState game = Start();
        game.SendSettlers(Plan(game), 8);
        JsonNode save = JsonNode.Parse(SaveSerializer.Serialize(game))!;
        save["Village"]!["Settlers"]![0]![property] = value;
        Assert.Throws<SaveFormatException>(() => SaveSerializer.Deserialize(save.ToJsonString()));
    }
}
