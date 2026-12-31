using Crownless.Simulation.Neighbors;
using Crownless.Simulation.People;
using Crownless.Simulation.Time;

namespace Crownless.Simulation.Realms;

/// <summary>Rulers of foreign kingdoms: old age, death and what it does to their vassals. All numbers are starting values.</summary>
internal static class RulerBehavior
{
    // Age in years
    private const int MinFounderAge = 45;
    private const int MaxFounderAge = 70;
    private const int MinHeirAge = 25;
    private const int MaxHeirAge = 50;

    /// <summary>From here on dying within a year becomes one percent more likely with every year of age.</summary>
    private const int FrailFrom = 45;

    /// <summary>Anyone can fall ill or have an accident.</summary>
    private const int MinDeathPercentPerYear = 1;

    // Consequences
    private const float Mourning = -15f;

    /// <summary>After a greedy ruler many no longer want to belong.</summary>
    private const float Relief = -25f;
    private const float WearinessInWar = 15f;
    private const int GreedyPercent = 40;

    /// <summary>Someone from the village who founds a kingdom.</summary>
    public static Ruler CreateFounder(GameState game) => Create(game, MinFounderAge, MaxFounderAge);

    public static TributeLevel PickTribute(GameState game) => game.Random.Next(100) < GreedyPercent ? TributeLevel.Medium : TributeLevel.Low;

    public static int GetDeathPercentPerYear(int age) => Math.Max(MinDeathPercentPerYear, age - FrailFrom);

    public static void StartDay(GameState game, Kingdom kingdom)
    {
        if (game.Random.Next(100 * GameDate.DaysPerYear) < GetDeathPercentPerYear(kingdom.Ruler.GetAge(game.Date))) Die(game, kingdom);
    }

    /// <summary>The heir takes over at once, but not every vassal follows.</summary>
    public static void Die(GameState game, Kingdom kingdom)
    {
        Neighbor capital = game.FindNeighbor(kingdom.CapitalId)!;
        Ruler old = kingdom.Ruler;
        float shock = kingdom.IsGreedy ? Relief : Mourning;
        double strength = RealmBehavior.GetStrength(capital);
        List<Neighbor> leaving = [];
        foreach (Neighbor vassal in game.VassalsOf(kingdom))
        {
            Vassalage bond = vassal.Fealty!.Bond;
            bool wasUnhappy = bond.Unrest != Unrest.None;
            bond.ChangeLoyalty(shock);
            // Whoever only stayed out of fear goes at once. So does a wavering village the capital could not hold anyway.
            if (wasUnhappy || (bond.Unrest != Unrest.None && RealmBehavior.GetStrength(vassal) >= strength)) leaving.Add(vassal);
        }

        kingdom.Ruler = Create(game, MinHeirAge, MaxHeirAge);
        kingdom.Tribute = PickTribute(game);
        // The heir has no quarrel with you.
        kingdom.IsAngry = false;
        kingdom.Payments = 0;
        game.WarOf(kingdom)?.SideOf(kingdom)!.Tire(WearinessInWar);
        game.AddNews(new RulerDied(capital.Name, old.Name, old.IsFemale, old.GetAge(game.Date), kingdom.Ruler.Name, kingdom.Ruler.IsFemale));

        foreach (Neighbor vassal in leaving) KingdomBehavior.Release(game, vassal);
        foreach (Neighbor vassal in game.VassalsOf(kingdom)) vassal.Fealty!.Bond.Gold = kingdom.Tribute;
        if (leaving.Count > 0) game.AddNews(new VassalsLeft(capital.Name, leaving.Select(v => v.Name).ToList()));
    }

    private static Ruler Create(GameState game, int minAge, int maxAge)
    {
        bool isFemale = game.Random.Next(2) == 0;
        string name = ResidentNames.Pick(game.Random, isFemale, game.People.Select(p => p.Name).Concat(game.Kingdoms.Select(k => k.Ruler.Name)));
        long age = (long)minAge * GameDate.TicksPerYear + game.Random.Next((maxAge - minAge) * GameDate.TicksPerYear);
        return new Ruler { Name = name, IsFemale = isFemale, BornTick = game.Date.Tick - age };
    }
}
