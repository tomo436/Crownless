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

    /// <summary>If the ruler's own child follows, the vassals hardly waver.</summary>
    private const float OrderlySuccession = -8f;

    /// <summary>After a greedy ruler many no longer want to belong.</summary>
    private const float Relief = -25f;
    private const float WearinessInWar = 15f;
    private const int GreedyPercent = 40;

    // Children of rulers
    private const int HeirPercent = 65;
    private const int BirthPercentPerYear = 20;
    private const int MaxParentAge = 60;
    private const int MinGeneration = 20;
    private const int MaxGeneration = 36;
    private const int MinRulingAge = 16;

    /// <summary>Someone from the village who founds a kingdom.</summary>
    public static Ruler CreateFounder(GameState game)
    {
        Ruler founder = Create(game, MinFounderAge, MaxFounderAge);
        if (game.Fate.Next(100) < HeirPercent) founder.Heir = CreateHeir(game, founder);
        return founder;
    }

    public static TributeLevel PickTribute(GameState game) => game.Random.Next(100) < GreedyPercent ? TributeLevel.Medium : TributeLevel.Low;

    public static int GetDeathPercentPerYear(int age) => Math.Max(MinDeathPercentPerYear, age - FrailFrom);

    public static void StartDay(GameState game, Kingdom kingdom)
    {
        if (kingdom.Ruler.Heir is null && kingdom.Ruler.GetAge(game.Date) <= MaxParentAge && game.Fate.Next(100 * GameDate.DaysPerYear) < BirthPercentPerYear)
        {
            kingdom.Ruler.Heir = CreatePerson(game, game.Date.Tick);
        }
        if (game.Random.Next(100 * GameDate.DaysPerYear) < GetDeathPercentPerYear(kingdom.Ruler.GetAge(game.Date))) Die(game, kingdom);
    }

    /// <summary>The heir takes over at once, but not every vassal follows.</summary>
    public static void Die(GameState game, Kingdom kingdom)
    {
        Neighbor capital = game.FindNeighbor(kingdom.CapitalId)!;
        Ruler old = kingdom.Ruler;
        Ruler? heir = old.Heir?.GetAge(game.Date) >= MinRulingAge ? old.Heir : null;
        float shock = kingdom.IsGreedy ? Relief : heir is null ? Mourning : OrderlySuccession;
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

        kingdom.Ruler = heir ?? Create(game, MinHeirAge, MaxHeirAge);
        if (kingdom.Ruler.Heir is null && kingdom.Ruler.GetAge(game.Date) > MinGeneration && game.Fate.Next(100) < HeirPercent) kingdom.Ruler.Heir = CreateHeir(game, kingdom.Ruler);
        kingdom.Tribute = PickTribute(game);
        // The heir has no quarrel with you.
        kingdom.IsAngry = false;
        kingdom.Payments = 0;
        game.WarOf(kingdom)?.SideOf(kingdom)!.Tire(WearinessInWar);
        game.AddNews(new RulerDied(capital.Name, old.Name, old.IsFemale, old.GetAge(game.Date), kingdom.Ruler.Name, kingdom.Ruler.IsFemale, heir is not null));

        foreach (Neighbor vassal in leaving) KingdomBehavior.Release(game, vassal);
        foreach (Neighbor vassal in game.VassalsOf(kingdom)) vassal.Fealty!.Bond.Gold = kingdom.Tribute;
        if (leaving.Count > 0) game.AddNews(new VassalsLeft(capital.Name, leaving.Select(v => v.Name).ToList()));
    }

    /// <summary>A child one generation younger, at the latest born today.</summary>
    private static Ruler CreateHeir(GameState game, Ruler parent) =>
        CreatePerson(game, Math.Min(game.Date.Tick, parent.BornTick + game.Fate.Next(MinGeneration, MaxGeneration + 1) * (long)GameDate.TicksPerYear));

    /// <summary>Uses the random numbers of families.</summary>
    private static Ruler CreatePerson(GameState game, long bornTick)
    {
        bool isFemale = game.Fate.Next(2) == 0;
        return new Ruler { Name = ResidentNames.Pick(game.Fate, isFemale, GetNames(game)), IsFemale = isFemale, BornTick = bornTick };
    }

    private static IEnumerable<string> GetNames(GameState game) => game.People.Select(p => p.Name).Concat(game.Kingdoms.SelectMany(k => new[] { k.Ruler.Name, k.Ruler.Heir?.Name ?? "" }));

    private static Ruler Create(GameState game, int minAge, int maxAge)
    {
        bool isFemale = game.Random.Next(2) == 0;
        string name = ResidentNames.Pick(game.Random, isFemale, GetNames(game));
        long age = (long)minAge * GameDate.TicksPerYear + game.Random.Next((maxAge - minAge) * GameDate.TicksPerYear);
        return new Ruler { Name = name, IsFemale = isFemale, BornTick = game.Date.Tick - age };
    }
}
