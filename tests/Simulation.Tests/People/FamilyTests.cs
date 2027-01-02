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

/// <summary>Weddings, births, growing up, old age and the succession.</summary>
public class FamilyTests
{
    private static GameState NewGame()
    {
        GameState game = GameState.NewGame(42);
        game.HasDisasters = false;
        game.Stock[Resource.Bread] = game.Stock[Resource.Coal] = 100_000;
        return game;
    }

    private static Resident Add(GameState game, bool isFemale, int age, bool isLeader = false)
    {
        var person = new Resident
        {
            Id = game.NextResidentId++, Name = $"Person {game.NextResidentId}", IsFemale = isFemale, IsLeader = isLeader, IsChild = age < Resident.AdultAge,
            BornTick = game.Date.Tick - age * GameDate.TicksPerYear / 2, Tile = game.Map.Start with { Y = game.Map.Start.Y + 2 },
        };
        game.AddResident(person);
        return person;
    }

    private static void Kill(GameState game, Resident resident)
    {
        resident.Satiety = 0;
        resident.Health = 0.01f;
        game.Advance();
        Assert.DoesNotContain(resident, game.Residents);
    }

    private static void Pair(Resident a, Resident b) => (a.SpouseId, b.SpouseId) = (b.Id, a.Id);

    [Fact]
    public void CouplesFormAndHaveChildrenWhileThereIsRoom()
    {
        GameState game = NewGame();
        for (int i = 0; i < 4; i++) Player.BuildFinished(game, StructureKind.Hut);
        for (int i = 0; i < 6; i++) Add(game, isFemale: i % 2 == 0, age: 22);
        var news = new List<News>();
        for (int i = 0; i < 3 * GameDate.TicksPerYear; i++)
        {
            game.Advance();
            news.AddRange(game.TakeNews());
            Assert.True(game.Villagers <= game.Housing);
        }
        Assert.NotEmpty(news.OfType<CoupleMarried>());
        List<Resident> children = game.Residents.Where(r => r.IsChild).ToList();
        Assert.True(children.Count >= 3, $"{children.Count} children");
        Assert.Equal(news.OfType<ChildBorn>().Count(), game.Chronicle.Births);
        Assert.All(game.Residents.Where(r => r.SpouseId != 0), r =>
        {
            Resident partner = game.FindSpouse(r)!;
            Assert.Equal(r.Id, partner.SpouseId);
            Assert.NotEqual(r.IsFemale, partner.IsFemale);
        });
        Assert.All(children, c => Assert.True(c.EmployerId is null && c.SquadId == 0 && c.MotherId != 0 && c.FatherId != 0));
    }

    [Theory]
    [InlineData(false, 100_000)]
    [InlineData(true, 10)]
    public void NobodyIsBornWithoutABedOrFood(bool hasRoom, int bread)
    {
        GameState game = NewGame();
        Pair(Add(game, true, 22), Add(game, false, 22));
        if (hasRoom) Player.BuildFinished(game, StructureKind.Hut);
        for (int i = 0; i < 400; i++)
        {
            game.Stock[Resource.Bread] = bread;
            FamilyBehavior.StartDay(game);
        }
        Assert.DoesNotContain(game.Residents, r => r.IsChild);
    }

    [Fact]
    public void ChildrenEatHalfAndNeitherWorkNorFight()
    {
        GameState game = NewGame();
        int portions = Provisions.CountPortions(game);
        Resident child = Add(game, true, 6), other = Add(game, false, 6);
        Assert.Equal(portions + 1, Provisions.CountPortions(game));
        Player.BuildFinished(game, StructureKind.Woodcutter);
        Player.BuildFinished(game, StructureKind.Farmhouse);
        for (int i = 0; i < 100; i++) game.Advance();
        Assert.Null(child.EmployerId);
        Resident adult = game.Residents[1];
        (child.Satiety, adult.Satiety) = (100, 100);
        Assert.Equal(3, game.CallMilitia());
        Assert.Equal((0, 0), (child.SquadId, other.SquadId));
        for (int i = 0; i < 300; i++) game.Advance();
        Assert.Equal(100 - adult.Satiety, 2 * (100 - child.Satiety), 1f);
        Assert.Throws<ArgumentException>(() => game.NameSuccessor(child));
    }

    [Fact]
    public void ChildrenGrowUpAfterEightYears()
    {
        GameState game = NewGame();
        Resident child = FamilyBehavior.GiveBirth(game, game.Residents[0], game.Residents[1]);
        Assert.Equal(0, child.AgeAt(game.Date));
        Assert.False(FamilyBehavior.IsAdult(child, new GameDate(8 * GameDate.TicksPerYear - 1)));
        Assert.True(FamilyBehavior.IsAdult(child, new GameDate(8 * GameDate.TicksPerYear)));

        Resident teenager = Add(game, false, 15);
        for (int i = 0; i < GameDate.TicksPerYear / 2 + GameDate.TicksPerDay; i++) game.Advance();
        Assert.False(teenager.IsChild);
        Assert.Contains(game.TakeNews(), n => n is ChildGrewUp grown && grown.Name == teenager.Name);
    }

    [Theory]
    [InlineData(40, 0)]
    [InlineData(58, 0)]
    [InlineData(70, 36)]
    [InlineData(95, 100)]
    public void OldAgeBecomesMoreLikely(int age, int percent) => Assert.Equal(percent, FamilyBehavior.GetDeathPercentPerYear(age));

    [Fact]
    public void TheOldDieOfOldAge()
    {
        GameState game = NewGame();
        Resident old = Add(game, false, 100);
        for (int i = 0; i < 1000 && old.Health > 0; i++) FamilyBehavior.StartDay(game);
        game.Advance();
        Assert.Equal((old.Name, DeathCause.OldAge), Assert.Single(game.TakeNews().OfType<ResidentDied>().Select(n => (n.Name, n.Cause))));
    }

    [Fact]
    public void TheLeaderMarriesAndTheVillageCelebrates()
    {
        GameState game = NewGame();
        Resident leader = game.Leader!, partner = game.Residents[1];
        partner.Contentment = 40;
        Assert.Equal(MarriageProblem.Unwilling, game.CheckMarriage(partner));
        partner.Contentment = 60;
        Assert.Equal(MarriageProblem.None, game.CheckMarriage(partner));
        int food = game.Stock.Food;
        Assert.True(game.TryMarry(partner));
        Assert.Equal(food - GameState.FeastMeals, game.Stock.Food);
        Assert.Equal(70, partner.Contentment);
        Assert.Same(partner, game.FindSpouse(leader));
        Assert.Same(partner, game.Successor);
        Assert.True(game.IsDynastySafe);
        Assert.Equal(MarriageProblem.Married, game.CheckMarriage(game.Residents[2]));
        Assert.False(game.TryMarry(game.Residents[2]));
        Assert.True(Assert.Single(game.TakeNews().OfType<CoupleMarried>()).IsLeaderWedding);
    }

    [Fact]
    public void RelativesAndChildrenCannotMarryTheLeader()
    {
        GameState game = NewGame();
        Resident child = FamilyBehavior.GiveBirth(game, game.Leader!, game.Residents[1]);
        Assert.Equal(MarriageProblem.TooYoung, game.CheckMarriage(child));
        child.IsChild = false;
        child.Contentment = 100;
        Assert.Equal(MarriageProblem.Related, game.CheckMarriage(child));
        Assert.Equal(MarriageProblem.NoLeader, game.CheckMarriage(game.Leader!));
        game.Stock[Resource.Bread] = 3;
        game.Residents[2].Contentment = 100;
        Assert.Equal(MarriageProblem.NoFeast, game.CheckMarriage(game.Residents[2]));
    }

    [Fact]
    public void TheEldestGrownChildInheritsWithoutAnAppointment()
    {
        GameState game = NewGame();
        Resident leader = game.Leader!, partner = game.Residents[1];
        Assert.Null(game.Successor);
        game.TryMarry(partner);
        Resident younger = FamilyBehavior.GiveBirth(game, leader, partner), elder = FamilyBehavior.GiveBirth(game, leader, partner);
        Assert.True(younger.IsOfRulingFamily);
        Assert.Same(partner, game.Successor);
        elder.IsChild = false;
        Assert.Same(elder, game.Successor);
        Assert.False(game.IsSuccessorAppointed);
        Kill(game, leader);
        Assert.Same(elder, game.Leader);
        Assert.Equal(new LeaderSucceeded(elder.Name, IsFamily: true), Assert.Single(game.TakeNews().OfType<LeaderSucceeded>()));
        Assert.Equal([leader.Name, elder.Name], game.Chronicle.Reigns.Select(r => r.Name));
        Assert.True(younger.IsOfRulingFamily);
    }

    [Theory]
    [InlineData(true, 60)]
    [InlineData(false, 45)]
    public void AStrangerOnTheThroneCostsLoyalty(bool isFamily, float loyalty)
    {
        GameState game = NewGame();
        Neighbor village = game.Neighbors[0];
        RealmBehavior.Subjugate(game, village);
        village.Vassalage!.Loyalty = 60;
        Resident leader = game.Leader!, next = game.Residents[1];
        if (isFamily) game.TryMarry(next);
        game.NameSuccessor(next);
        Assert.Equal(isFamily, game.IsDynastySafe);
        Kill(game, leader);
        Assert.Equal(loyalty, village.Vassalage.Loyalty, 0.5f);
        Assert.Equal(isFamily, game.Chronicle.Reigns[^1].IsFamily);
        Assert.Same(next, Assert.Single(game.Residents, r => r.IsOfRulingFamily));
    }

    [Fact]
    public void FamiliesMournMoreThanNeighbours()
    {
        GameState game = NewGame();
        Resident dead = game.Residents[1], widow = game.Residents[2], friend = game.Residents[3];
        Pair(dead, widow);
        (widow.Contentment, friend.Contentment) = (80, 80);
        Kill(game, dead);
        Assert.Equal(25, friend.Contentment - widow.Contentment, 1f);
        FamilyBehavior.StartDay(game);
        Assert.Equal(0, widow.SpouseId);
    }

    [Theory]
    [InlineData(1, 100, 1.08f)]
    [InlineData(10, 100, 0.9f)]
    public void AdministrationSpeedsUpWork(int skill, int ticks, float factor)
    {
        GameState game = NewGame();
        game.RemoveResident(game.Leader!);
        game.AddResident(new Resident { Id = 99, Name = "Test", IsLeader = true, Administration = skill, Tile = game.Map.Start with { Y = game.Map.Start.Y + 2 } });
        Assert.Equal(factor, Work.GetAdministrationFactor(game), 0.001f);
        var worker = new Resident { Id = 100, Name = "Worker", Task = new WorkTask(TaskKind.ChopTree) };
        Assert.Equal((int)(ticks * factor), Work.GetDuration(game, worker), 1f);
    }

    [Fact]
    public void FamiliesSurviveSavingAndTheGameContinuesTheSame()
    {
        GameState game = GameState.NewGame(7);
        game.Stock[Resource.Bread] = game.Stock[Resource.Coal] = 100_000;
        for (int i = 0; i < 4; i++) Player.BuildFinished(game, StructureKind.Hut);
        for (int i = 0; i < 6; i++) Add(game, isFemale: i % 2 == 0, age: 22);
        game.TryMarry(game.Residents[1]);
        for (int i = 0; i < 2 * GameDate.TicksPerYear + 123; i++) game.Advance();
        GameState loaded = SaveSerializer.Deserialize(SaveSerializer.Serialize(game));
        Assert.Equal(game.Residents.Select(r => (r.IsChild, r.MotherId, r.SpouseId, r.IsOfRulingFamily, r.Administration)), loaded.Residents.Select(r => (r.IsChild, r.MotherId, r.SpouseId, r.IsOfRulingFamily, r.Administration)));
        Assert.Equal(game.Chronicle.Reigns, loaded.Chronicle.Reigns);
        for (int i = 0; i < GameDate.TicksPerYear; i++)
        {
            game.Advance();
            loaded.Advance();
        }
        Assert.Equal(SaveSerializer.Serialize(game), SaveSerializer.Serialize(loaded));
    }

    [Fact]
    public void InOldSaveGamesEveryoneIsSingleAndTheLeaderFoundsAFamily()
    {
        GameState game = NewGame();
        JsonNode data = JsonNode.Parse(SaveSerializer.Serialize(game))!;
        data["Version"] = 26;
        JsonObject village = data["Village"]!.AsObject();
        village.Remove("Fate");
        village.Remove("Disasters");
        village["Chronicle"]!.AsObject().Remove("Reigns");
        foreach (JsonNode? person in village["Residents"]!.AsArray())
        {
            foreach (string field in new[] { "IsChild", "MotherId", "FatherId", "SpouseId", "IsOfRulingFamily", "Administration", "SickTicks", "ImmuneUntilTick" }) person!.AsObject().Remove(field);
        }
        GameState loaded = SaveSerializer.Deserialize(data.ToJsonString());
        Assert.True(loaded.HasDisasters);
        Assert.Same(loaded.Leader, Assert.Single(loaded.Residents, r => r.IsOfRulingFamily));
        Assert.All(loaded.Residents, r => Assert.Equal((5, 0, false), (r.Administration, r.SpouseId, r.IsChild)));
        Assert.Equal(loaded.Leader!.Name, Assert.Single(loaded.Chronicle.Reigns).Name);
        for (int i = 0; i < GameDate.TicksPerSeason; i++) loaded.Advance();
    }
}
