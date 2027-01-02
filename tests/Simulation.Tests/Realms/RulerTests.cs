using System.Text.Json.Nodes;
using Crownless.Simulation.Neighbors;
using Crownless.Simulation.Realms;
using Crownless.Simulation.Saving;
using Crownless.Simulation.Time;
using Xunit;

namespace Crownless.Simulation.Tests;

/// <summary>Rulers of foreign kingdoms: age, death, succession and kingdoms that break apart afterwards.</summary>
public class RulerTests
{
    private static Ruler CreateRuler(GameState game, int age) => new() { Name = "Odo", IsFemale = false, BornTick = game.Date.Tick - (long)age * GameDate.TicksPerYear };

    [Fact]
    public void EveryKingdomHasARuler()
    {
        (GameState game, Kingdom kingdom, _, _) = KingdomTests.Start();
        Assert.InRange(kingdom.Ruler.GetAge(game.Date), 45, 70);
        Assert.DoesNotContain(game.People, p => p.Name == kingdom.Ruler.Name);
        Assert.Equal(kingdom.Ruler.GetAge(game.Date) + 3, kingdom.Ruler.GetAge(new GameDate(game.Date.Tick + 3 * GameDate.TicksPerYear)));
    }

    [Theory]
    [InlineData(25, 1)]
    [InlineData(46, 1)]
    [InlineData(60, 15)]
    [InlineData(80, 35)]
    public void OldRulersDieMoreOften(int age, int percent) => Assert.Equal(percent, RulerBehavior.GetDeathPercentPerYear(age));

    [Fact]
    public void AnOldRulerDiesEventually()
    {
        (GameState game, Kingdom kingdom, Neighbor capital, _) = KingdomTests.Start();
        kingdom.Ruler = CreateRuler(game, 80);
        for (int i = 0; i < 1000 && kingdom.Ruler.Name == "Odo"; i++) RulerBehavior.StartDay(game, kingdom);
        Assert.InRange(kingdom.Ruler.GetAge(game.Date), 25, 50);
        RulerDied news = Assert.Single(game.TakeNews().OfType<RulerDied>());
        Assert.Equal(new RulerDied(capital.Name, "Odo", false, 80, kingdom.Ruler.Name, kingdom.Ruler.IsFemale), news);
    }

    [Theory]
    [InlineData(TributeLevel.Low, 35)]
    [InlineData(TributeLevel.Medium, 25)]
    public void ContentVassalsOnlyWaver(TributeLevel tribute, float loyalty)
    {
        (GameState game, Kingdom kingdom, _, Neighbor vassal) = KingdomTests.Start();
        kingdom.Ruler.Heir = null;
        kingdom.Tribute = tribute;
        RulerBehavior.Die(game, kingdom);
        Assert.Same(kingdom, game.KingdomOf(vassal));
        Assert.Equal(loyalty, vassal.Fealty!.Bond.Loyalty);
        // The heir decides what is demanded from now on.
        Assert.Equal(kingdom.Tribute, vassal.Fealty.Bond.Gold);
    }

    [Theory]
    [InlineData(20, true, 42)]
    [InlineData(10, false, 35)]
    public void AGrownChildInheritsTheThroneAndCalmsTheVassals(int age, bool inherits, float loyalty)
    {
        (GameState game, Kingdom kingdom, _, Neighbor vassal) = KingdomTests.Start();
        kingdom.Tribute = TributeLevel.Low;
        Ruler child = CreateRuler(game, age);
        kingdom.Ruler.Heir = child;
        game.TakeNews();
        RulerBehavior.Die(game, kingdom);
        Assert.Equal(inherits, kingdom.Ruler == child);
        Assert.Equal(loyalty, vassal.Fealty!.Bond.Loyalty);
        Assert.Equal(inherits, Assert.Single(game.TakeNews().OfType<RulerDied>()).IsChild);
    }

    [Fact]
    public void HeirsAreAGenerationYoungerAndSurviveSaving()
    {
        (GameState game, Kingdom kingdom, _, _) = KingdomTests.Start();
        for (int i = 0; i < 50; i++)
        {
            Ruler founder = RulerBehavior.CreateFounder(game);
            if (founder.Heir is { } heir) Assert.InRange(founder.GetAge(game.Date) - heir.GetAge(game.Date), 19, 60);
        }
        kingdom.Ruler.Heir = CreateRuler(game, 18);
        Ruler loaded = SaveSerializer.Deserialize(SaveSerializer.Serialize(game)).Kingdoms[0].Ruler;
        Assert.Equal(("Odo", 18), (loaded.Heir!.Name, loaded.Heir.GetAge(game.Date)));
    }

    [Fact]
    public void UnhappyVassalsLeaveAndTheKingdomFallsApart()
    {
        (GameState game, Kingdom kingdom, Neighbor capital, Neighbor vassal) = KingdomTests.Start();
        vassal.Fealty!.Bond.Loyalty = 20;
        RulerBehavior.Die(game, kingdom);
        Assert.Null(vassal.Fealty);
        Assert.Contains(game.TakeNews(), n => n is VassalsLeft left && left.Kingdom == capital.Name && left.Villages.Single() == vassal.Name);
        KingdomBehavior.StartDay(game);
        Assert.Empty(game.Kingdoms);
        Assert.Contains(new KingdomFell(capital.Name), game.TakeNews());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AWeakCapitalLosesWaveringVassals(bool isWeak)
    {
        (GameState game, Kingdom kingdom, Neighbor capital, Neighbor vassal) = KingdomTests.Start();
        vassal.Fealty!.Bond.Loyalty = 30;
        (isWeak ? capital : vassal).WoundedFighters = 100;
        RulerBehavior.Die(game, kingdom);
        Assert.Equal(isWeak, vassal.Fealty is null);
    }

    [Fact]
    public void TheHeirHasNoQuarrelWithYou()
    {
        (GameState game, Kingdom kingdom, _, _) = KingdomTests.Start();
        kingdom.IsAngry = true;
        kingdom.Payments = 2;
        RulerBehavior.Die(game, kingdom);
        Assert.False(kingdom.IsAngry);
        Assert.Equal(0, kingdom.Payments);
    }

    [Fact]
    public void YourOathOutlivesYourLord()
    {
        (GameState game, Kingdom kingdom, _, _) = KingdomTests.Start();
        LordBehavior.Bind(game, kingdom, TributeLevel.Low);
        RulerBehavior.Die(game, kingdom);
        Assert.Equal(kingdom.CapitalId, game.Lord!.KingdomId);
        Assert.Equal(TributeLevel.Low, game.Lord.Tribute);
    }

    [Fact]
    public void RulersAreSaved()
    {
        (GameState game, Kingdom kingdom, _, _) = KingdomTests.Start();
        string save = SaveSerializer.Serialize(game);
        GameState copy = SaveSerializer.Deserialize(save);
        Assert.Equal(save, SaveSerializer.Serialize(copy));
        Assert.Equal(kingdom.Ruler.Name, copy.Kingdoms[0].Ruler.Name);
        Assert.Equal(kingdom.Ruler.GetAge(game.Date), copy.Kingdoms[0].Ruler.GetAge(copy.Date));
    }

    [Fact]
    public void KingdomsFromOlderSavesCrownARuler()
    {
        (GameState game, _, _, _) = KingdomTests.Start();
        JsonNode save = JsonNode.Parse(SaveSerializer.Serialize(game))!;
        save["Version"] = 23;
        save["Village"]!["Kingdoms"]![0]!.AsObject().Remove("Ruler");
        Assert.InRange(SaveSerializer.Deserialize(save.ToJsonString()).Kingdoms[0].Ruler.GetAge(game.Date), 45, 70);
    }

    [Theory]
    [InlineData("""{"Name":"","IsFemale":false,"BornTick":0}""")]
    [InlineData("""{"Name":"Odo","IsFemale":false,"BornTick":999999999}""")]
    public void BrokenRulersAreRejected(string ruler)
    {
        (GameState game, _, _, _) = KingdomTests.Start();
        JsonNode save = JsonNode.Parse(SaveSerializer.Serialize(game))!;
        save["Village"]!["Kingdoms"]![0]!["Ruler"] = JsonNode.Parse(ruler);
        Assert.Throws<SaveFormatException>(() => SaveSerializer.Deserialize(save.ToJsonString()));
    }
}
