using Crownless.Simulation.Economy;
using Crownless.Simulation.Neighbors;
using Crownless.Simulation.Time;
using Crownless.Simulation.Trade;

namespace Crownless.Simulation.Victory;

/// <summary>Checks every morning whether a goal has been reached. All numbers are starting values open to balancing.</summary>
internal static class VictoryBehavior
{
    /// <summary>This many vassals make your village the capital of a kingdom.</summary>
    public const int VassalsForKingdom = 3;

    /// <summary>On this many new years in a row your village has to be the wealthiest.</summary>
    public const int YearsForRichest = 3;

    /// <summary>Nobody calls a village rich that owns less than this.</summary>
    public const int MinWealth = 1500;

    public static void StartDay(GameState game)
    {
        if (game.Date.Tick % GameDate.TicksPerYear == 0) game.RichYears = IsRichest(game) ? game.RichYears + 1 : 0;
        foreach (VictoryGoal goal in Enum.GetValues<VictoryGoal>())
        {
            if (game.Chronicle.HasReached(goal) || !IsReached(game, goal)) continue;
            game.Chronicle.Add(new Triumph(goal, game.Date.Tick));
            game.AddNews(new GoalReached(goal));
        }
    }

    public static VictoryProgress GetProgress(GameState game)
    {
        Neighbor? rival = FindRival(game);
        List<Neighbor> inhabited = game.Neighbors.Where(n => !n.IsAbandoned).ToList();
        return new VictoryProgress(game.Vassals.Count(), game.Lord is null, GetWealth(game.Stock), rival?.Name, rival is null ? 0 : GetWealth(rival.Stock),
            game.RichYears, inhabited.Count(n => IsBound(game, n)), inhabited.Count, game.Kingdoms.Count);
    }

    /// <summary>Value of all goods at base prices plus the gold.</summary>
    public static int GetWealth(Stock stock) => stock.Contents.Sum(g => g.Amount * (g.Resource == Resource.Gold ? 1 : Prices.GetBasePrice(g.Resource)));

    private static bool IsReached(GameState game, VictoryGoal goal) => goal switch
    {
        VictoryGoal.Kingdom => game.Lord is null && game.Vassals.Count() >= VassalsForKingdom,
        VictoryGoal.RichestTown => game.RichYears >= YearsForRichest,
        // Alliances alone do not make a realm, so it takes a kingdom of your own.
        VictoryGoal.UnitedRealm => IsReached(game, VictoryGoal.Kingdom) && game.Kingdoms.Count == 0 && game.Neighbors.All(n => n.IsAbandoned || IsBound(game, n)),
        _ => false,
    };

    private static bool IsRichest(GameState game) =>
        GetWealth(game.Stock) is var wealth && wealth >= MinWealth && (FindRival(game) is not { } rival || wealth > GetWealth(rival.Stock));

    private static bool IsBound(GameState game, Neighbor village) =>
        village.Vassalage is not null || (village.Alliance is not null && game.KingdomOf(village) is null);

    private static Neighbor? FindRival(GameState game) => game.Neighbors.Where(n => !n.IsAbandoned).MaxBy(n => GetWealth(n.Stock));
}
