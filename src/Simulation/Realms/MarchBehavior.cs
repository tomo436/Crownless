using Crownless.Simulation.Combat;
using Crownless.Simulation.Economy;
using Crownless.Simulation.Neighbors;
using Crownless.Simulation.Time;
using Crownless.Simulation.Trade;
using Crownless.Simulation.World;

namespace Crownless.Simulation.Realms;

/// <summary>Armies of foreign kingdoms on the way to other villages: gathering, marching, losses and the way home.</summary>
internal static class MarchBehavior
{
    private const int PreparationDays = 2;
    /// <summary>Your allies notice early what is brewing, so that there is time to help.</summary>
    private const int DaysToWarnAlly = 2;
    private const int MinSize = 3;

    /// <summary>The rest guards the villages.</summary>
    private const double CapitalShare = 0.8;
    private const double VassalShare = 0.5;

    /// <summary>The army stops this far from the village fire.</summary>
    private const int ArrivalDistance = 3;

    /// <summary>People cannot cover more than this in a day, not even on roads.</summary>
    private const double MaxTilesPerDay = 60;

    // Losses, as a share of the army
    private const int WinnerLossDivisor = 10;
    private const int LoserLossDivisor = 5;
    private const int WoundedDivisor = 3;

    /// <summary>Fighting strength of the army the kingdom could send out today.</summary>
    public static double GetStrength(GameState game, Kingdom kingdom) => GetContingents(game, kingdom).Sum(c => GetStrength(game, c));

    public static double GetStrength(GameState game, March march) => march.Contingents.Sum(c => GetStrength(game, c));

    /// <summary>Starts gathering an army if it can arrive before winter.</summary>
    public static bool TryStart(GameState game, Kingdom kingdom, Neighbor target, bool isWar)
    {
        Neighbor capital = game.FindNeighbor(kingdom.CapitalId)!;
        int preparation = PreparationDays + (target.Alliance is null ? 0 : DaysToWarnAlly), daysLeft = CaravanBehavior.DaysUntilWinter(game.Date) - preparation;
        // The search for a route is expensive, so the straight line rules out what is hopeless anyway.
        if (NeighborTrade.Distance(capital, target) / MaxTilesPerDay >= daysLeft) return false;
        TilePos start = capital.Square.FirstOrDefault(t => game.Map.IsWalkable(t) && game.IsOnMainland(t), capital.Center);
        if (game.Pathfinder.FindPath(start, target.Square.ToList()) is not { Count: > 0 } path) return false;
        List<TilePos> route = [start, .. path.TakeWhile(t => target.DistanceTo(t) > ArrivalDistance)];
        if (route.Count < 2 || ColumnWalk.CountTicks(game, route) >= (long)daysLeft * GameDate.TicksPerDay) return false;
        kingdom.March = new March { VillageId = target.Id, IsWar = isWar, StartsTick = game.Date.Tick + preparation * GameDate.TicksPerDay, Route = route };
        PleaBehavior.AnnounceArmy(game, kingdom, target);
        return true;
    }

    /// <summary>Estimated days until the battle, or until everyone is home on the way back.</summary>
    public static int GetDaysLeft(GameState game, March march)
    {
        int ticks = ColumnWalk.GetTicksLeft(game, march);
        long wait = march.HasStarted ? 0 : Math.Max(0, march.StartsTick - game.Date.Tick);
        return (int)((Math.Max(1, ticks) + wait + GameDate.TicksPerDay - 1) / GameDate.TicksPerDay);
    }

    /// <summary>Once per tick.</summary>
    public static void Update(GameState game)
    {
        foreach (Kingdom kingdom in game.Kingdoms.ToArray())
        {
            if (kingdom.March is { } march) Advance(game, kingdom, march);
        }
    }

    /// <summary>The army disbands immediately, and everyone is at home again.</summary>
    public static void End(GameState game, Kingdom kingdom)
    {
        if (kingdom.March is not { } march) return;
        kingdom.March = null;
        foreach (Contingent contingent in march.Contingents) game.FindNeighbor(contingent.VillageId)!.AwayFighters -= contingent.Count;
    }

    /// <summary>The village no longer belongs to the kingdom. Its people leave the army.</summary>
    public static void Recall(GameState game, Neighbor village)
    {
        foreach (Kingdom kingdom in game.Kingdoms)
        {
            if (kingdom.March is not { } march || march.Contingents.FirstOrDefault(c => c.VillageId == village.Id) is not { } contingent) continue;
            village.AwayFighters -= contingent.Count;
            march.Contingents = march.Contingents.Where(c => c != contingent).ToList();
            if (march.Contingents.Count == 0) kingdom.March = null;
        }
    }

    /// <summary>Some die, others limp home. The losers lose twice as many.</summary>
    public static void Suffer(GameState game, March march, bool isWon)
    {
        int dead = Math.Max(1, march.Size / (isWon ? WinnerLossDivisor : LoserLossDivisor));
        var left = new List<Contingent>();
        foreach (Contingent contingent in march.Contingents)
        {
            Neighbor home = game.FindNeighbor(contingent.VillageId)!;
            // The largest group comes first, so it bears most of the losses.
            int fallen = Math.Min(dead, contingent.Count), wounded = (contingent.Count - fallen) / WoundedDivisor;
            dead -= fallen;
            home.Residents = Math.Max(1, home.Residents - fallen);
            home.WoundedFighters += wounded;
            home.AwayFighters -= fallen + wounded;
            if (contingent.Count > fallen + wounded) left.Add(contingent with { Count = contingent.Count - fallen - wounded });
        }
        march.Contingents = left;
    }

    private static void Advance(GameState game, Kingdom kingdom, March march)
    {
        if (!march.HasStarted)
        {
            if (game.Date.Tick >= march.StartsTick) SetOff(game, kingdom, march);
            return;
        }
        if (!march.IsReturning && !IsWorthwhile(game, kingdom, march)) TurnBack(march);
        ColumnWalk.Result result = ColumnWalk.Advance(game, march);
        if (result == ColumnWalk.Result.Blocked || (result == ColumnWalk.Result.Arrived && march.IsReturning)) End(game, kingdom);
        else if (result == ColumnWalk.Result.Arrived) Arrive(game, kingdom, march);
    }

    private static void SetOff(GameState game, Kingdom kingdom, March march)
    {
        List<Contingent> contingents = GetContingents(game, kingdom).ToList();
        if (contingents.Sum(c => c.Count) < MinSize || !IsWorthwhile(game, kingdom, march))
        {
            kingdom.March = null;
            return;
        }
        march.Contingents = contingents;
        foreach (Contingent contingent in contingents) game.FindNeighbor(contingent.VillageId)!.AwayFighters += contingent.Count;
    }

    private static void Arrive(GameState game, Kingdom kingdom, March march)
    {
        TurnBack(march);
        Neighbor target = game.FindNeighbor(march.VillageId)!;
        if (march.IsWar) WarBehavior.Assault(game, kingdom, march, target);
        else KingdomBehavior.AttackVillage(game, kingdom, march, target);
        // The kingdom may have fallen apart, or nobody is left.
        if (kingdom.March == march && march.Contingents.Count == 0) kingdom.March = null;
    }

    private static void TurnBack(March march)
    {
        march.IsReturning = true;
        march.StepElapsed = 0;
    }

    /// <summary>In the meantime the village may have changed sides, been abandoned or be under attack by you.</summary>
    private static bool IsWorthwhile(GameState game, Kingdom kingdom, March march)
    {
        Neighbor target = game.FindNeighbor(march.VillageId)!;
        if (target.IsAbandoned || target.Battle is not null) return false;
        return march.IsWar ? game.KingdomOf(target) is { } enemy && game.EnemyOf(kingdom) == enemy : target.Vassalage is not null || target.Alliance is not null;
    }

    /// <summary>How many people each village can spare, the capital first.</summary>
    private static IEnumerable<Contingent> GetContingents(GameState game, Kingdom kingdom)
    {
        Neighbor capital = game.FindNeighbor(kingdom.CapitalId)!;
        return game.VassalsOf(kingdom).Where(v => v.Fealty!.Bond.Unrest == Unrest.None && v.Battle is null)
            .Select(v => new Contingent(v.Id, (int)(v.Fighters * VassalShare)))
            .Prepend(new Contingent(capital.Id, (int)(capital.Fighters * CapitalShare)))
            .Where(c => c.Count > 0);
    }

    private static double GetStrength(GameState game, Contingent contingent)
    {
        Stock stock = game.FindNeighbor(contingent.VillageId)!.Stock;
        return RealmBehavior.GetStrength(contingent.Count, stock[Resource.Swords] + stock[Resource.Bows]);
    }
}
