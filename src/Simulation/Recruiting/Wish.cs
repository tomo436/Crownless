using Crownless.Simulation.Economy;
using Crownless.Simulation.World;

namespace Crownless.Simulation.Recruiting;

/// <summary>What a stranger needs in order to stay.</summary>
public enum Wish : byte
{
    Home,
    Work,
    Food,
    Warmth,
    /// <summary>Enough trained soldiers. Nobody asks for this until there are bandits.</summary>
    Protection,
    /// <summary>A signing gift, paid when moving in or when the promise is kept.</summary>
    Gold,
}

public static class Wishes
{
    /// <summary>This many meals per head count as a well-filled storage.</summary>
    public const int MealsPerPerson = 6;

    /// <summary>Amount of the signing gift.</summary>
    public const int WelcomeGold = 15;

    /// <summary>One soldier is needed for this many residents.</summary>
    private const int ResidentsPerSoldier = 10;

    public static int SoldiersNeeded(int residents) => (residents + ResidentsPerSoldier - 1) / ResidentsPerSoldier;

    /// <summary>Can the village fulfil this wish with this many residents?</summary>
    internal static bool IsMet(GameState game, Wish wish, int residents) => wish switch
    {
        Wish.Home => game.Housing >= residents,
        Wish.Work => CountWorkplaces(game) + game.Residents.Count(r => r.Soldier != Combat.SoldierKind.None) >= residents - game.Residents.Count(r => r.IsChild) - (game.Leader is null ? 0 : 1),
        Wish.Food => game.Stock.Food >= MealsPerPerson * residents,
        Wish.Warmth => game.Stock[Resource.Coal] >= Provisions.CoalForWinter(game, residents),
        Wish.Protection => game.Residents.Count(r => r.IsTrainedSoldier) >= SoldiersNeeded(residents),
        Wish.Gold => game.Stock[Resource.Gold] >= WelcomeGold,
        _ => throw new ArgumentOutOfRangeException(nameof(wish)),
    };

    /// <summary>Pays the signing gift. All other wishes cost nothing once they are fulfilled.</summary>
    internal static void Pay(GameState game, Wish wish)
    {
        if (wish == Wish.Gold) game.Stock[Resource.Gold] -= WelcomeGold;
    }

    private static int CountWorkplaces(GameState game) =>
        game.Map.Structures.Where(s => s.IsBuilt && s.Priority != WorkPriority.Off).Sum(s => s.Info.WorkSlots);
}
