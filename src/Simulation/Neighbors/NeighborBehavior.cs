using Crownless.Simulation.Economy;
using Crownless.Simulation.People;
using Crownless.Simulation.Recruiting;
using Crownless.Simulation.Time;
using Crownless.Simulation.World;

namespace Crownless.Simulation.Neighbors;

/// <summary>Makes neighbouring villages work, eat, trade, grow and shrink every day.</summary>
internal static class NeighborBehavior
{
    // Growth
    private const double GrowthPerHead = 0.016;
    private const int DaysOfFoodToGrow = 10;
    private const float MoodToGrow = 45f;
    private const int WoodPerHouse = 10;

    // Hardship
    private const double LeavingPerDay = 0.08;
    private const double FreezingPerDay = 0.02;
    private const int MinVillageSize = 6;
    private const int RefugeePercent = 35;
    private const int MovesToNeighborPercent = 50;

    private const float MoodPerDay = 3f;

    /// <summary>This close to the village fire the leader counts as a visitor.</summary>
    private const int VisitRange = 4;

    private const float GuestSatiety = 60f;

    // Villages forgive over time, but that does not turn them into friends.
    private const float ForgivenessPerDay = 0.25f;
    private const float ForgivesUpTo = 40f;

    public static void StartDay(GameState game)
    {
        GameDate date = game.Date;
        foreach (Neighbor neighbor in game.Neighbors)
        {
            if (neighbor.IsAbandoned) continue;
            if (neighbor.WoundedFighters > 0) neighbor.WoundedFighters--;
            if (neighbor.Relation < ForgivesUpTo) neighbor.ChangeRelation(Math.Min(ForgivenessPerDay, ForgivesUpTo - neighbor.Relation));
            if (date.Tick % GameDate.TicksPerYear == 0)
            {
                neighbor.ResidentsAtNewYear = neighbor.Residents;
                neighbor.Harvest = NeighborEconomy.PickHarvest(game.Random);
            }
            NeighborEconomy.Work(neighbor, date, game.Random);
            (double hungry, bool isFreezing) = NeighborEconomy.Consume(neighbor, date, game.Random);
            UpdateMood(neighbor, date, hungry, isFreezing);
            Suffer(game, neighbor, hungry, isFreezing);
            if (!neighbor.IsAbandoned) Grow(game, neighbor);
        }
        if (date.Season != Season.Winter) NeighborTrade.StartDay(game);
        NeighborRaids.StartDay(game);
    }

    /// <summary>Anyone visiting a village learns about supplies and prices and gets something to eat.</summary>
    public static void UpdateVisit(GameState game)
    {
        if (game.Leader is not { } leader || FindVisited(game, leader.Tile) is not { } neighbor) return;

        if (neighbor.LastVisit is not { } last || game.Date.Tick - last.Tick >= GameDate.TicksPerDay / 2) Look(game, neighbor);
        if (!neighbor.IsHostile && leader.Satiety < GuestSatiety && neighbor.Stock.TryTakeMeal()) leader.Satiety = Needs.Clamp(leader.Satiety + Needs.MealValue);
    }

    /// <summary>Guests can also warm up at the fire of an inhabited village.</summary>
    public static bool IsAtFire(GameState game, TilePos tile)
    {
        foreach (Neighbor neighbor in game.Neighbors)
        {
            if (!neighbor.IsAbandoned && neighbor.DistanceTo(tile) <= VisitRange) return true;
        }
        return false;
    }

    /// <summary>Measures the real route the first time, because mountains and lakes cost much more than the straight line.</summary>
    public static int GetTravelDays(GameState game, Neighbor neighbor)
    {
        if (neighbor.TravelTicks == 0) neighbor.TravelTicks = Math.Max(1, MeasureTravel(game, neighbor));
        return (neighbor.TravelTicks + GameDate.TicksPerDay - 1) / GameDate.TicksPerDay;
    }

    private static int MeasureTravel(GameState game, Neighbor neighbor)
    {
        TilePos last = game.Map.Start;
        int ticks = 0;
        // With its own pathfinder, otherwise merely looking at a village would change the course of the game.
        foreach (TilePos tile in new Pathfinder(game.Map).FindPath(last, neighbor.Square.ToList()) ?? [])
        {
            ticks += Pathfinder.StepTicks(game.Map, tile, tile.X != last.X && tile.Y != last.Y);
            last = tile;
        }
        return ticks;
    }

    /// <summary>Whether someone on this tile counts as a visitor of the village.</summary>
    public static bool IsVisiting(Neighbor neighbor, TilePos tile) => !neighbor.IsAbandoned && neighbor.DistanceTo(tile) <= VisitRange;

    private static Neighbor? FindVisited(GameState game, TilePos tile) => game.Neighbors.FirstOrDefault(n => IsVisiting(n, tile));

    private static void Look(GameState game, Neighbor neighbor)
    {
        bool isFirst = neighbor.LastVisit is null;
        Remember(game, neighbor);
        game.AddNews(new NeighborVisited(neighbor.Name, isFirst));
    }

    /// <summary>Remembers today's supplies and thereby prices.</summary>
    public static void Remember(GameState game, Neighbor neighbor)
    {
        var stock = new Stock();
        foreach (Goods goods in neighbor.Stock.Contents) stock.Add(goods);
        neighbor.LastVisit = new Visit(game.Date.Tick, neighbor.Residents, stock);
    }

    private static void UpdateMood(Neighbor neighbor, GameDate date, double hungry, bool isFreezing)
    {
        double days = NeighborEconomy.DaysOfFood(neighbor);
        float target = 45f + (days >= 12 ? 25 : days >= 5 ? 10 : 0) - (float)(50 * hungry) - (isFreezing ? 30 : 0);
        if (neighbor.Stock[Resource.Salt] > 0) target += 10;
        if (neighbor.Stock[Resource.Clothes] > 0) target += date.Season == Season.Winter ? 15 : 5;
        neighbor.Mood = Math.Clamp(neighbor.Mood + Math.Clamp(target - neighbor.Mood, -MoodPerDay, MoodPerDay), 0, 100);
    }

    private static void Suffer(GameState game, Neighbor neighbor, double hungry, bool isFreezing)
    {
        bool wasHungry = neighbor.IsHungry;
        // Anyone can cope with a few missed meals.
        neighbor.HungryDays = hungry > 0.2 ? Math.Min(neighbor.HungryDays + 1, 10) : Math.Max(neighbor.HungryDays - 1, 0);
        if (neighbor.IsHungry && !wasHungry) game.AddNews(new NeighborStarves(neighbor.Name));

        double share = (neighbor.IsHungry ? LeavingPerDay * hungry : 0) + (isFreezing ? FreezingPerDay : 0);
        int leaving = Math.Min(neighbor.Residents, NeighborEconomy.Round(neighbor.Residents * share, game.Random));
        // The last ones give up together, even if bandits killed the others.
        if (neighbor.Residents - leaving < MinVillageSize) leaving = neighbor.Residents;
        neighbor.Residents -= leaving;
        for (int i = 0; i < leaving; i++) Resettle(game, neighbor);
        if (neighbor.IsAbandoned) game.AddNews(new NeighborAbandoned(neighbor.Name));
    }

    /// <summary>Some seek refuge with the player, others in a village with enough food. The rest move far away or die.</summary>
    private static void Resettle(GameState game, Neighbor home)
    {
        if (game.Random.Next(100) < RefugeePercent && StrangerBehavior.TryArriveFrom(game, home)) return;
        if (game.Random.Next(100) >= MovesToNeighborPercent) return;
        Neighbor? refuge = game.Neighbors
            .Where(n => n != home && !n.IsAbandoned && NeighborEconomy.DaysOfFood(n) >= DaysOfFoodToGrow && n.Residents < n.HouseCount * Neighbor.ResidentsPerHouse)
            .MinBy(n => (NeighborTrade.Distance(n, home), n.Id));
        if (refuge is not null) refuge.Residents++;
    }

    private static void Grow(GameState game, Neighbor neighbor)
    {
        if (game.Date.Season == Season.Winter || neighbor.Mood < MoodToGrow || NeighborEconomy.DaysOfFood(neighbor) < DaysOfFoodToGrow) return;

        int limit = Math.Min(Neighbor.MaxResidents, neighbor.Plots.Count * Neighbor.ResidentsPerHouse);
        double growth = neighbor.Residents * GrowthPerHead * (neighbor.Mood / 100) * (1 - neighbor.Residents / (double)limit);
        int born = NeighborEconomy.Round(Math.Max(0, growth), game.Random);
        for (int i = 0; i < born; i++)
        {
            if (neighbor.Residents >= neighbor.HouseCount * Neighbor.ResidentsPerHouse && !TryBuildHouse(game, neighbor)) return;
            neighbor.Residents++;
        }
    }

    private static bool TryBuildHouse(GameState game, Neighbor neighbor)
    {
        if (neighbor.HouseCount >= neighbor.Plots.Count || neighbor.Stock[Resource.Wood] < WoodPerHouse) return false;

        List<TilePos> tiles = WorldMap.GetArea(neighbor.Plots[neighbor.HouseCount]).ToList();
        // If someone is standing or walking there right now, building happens on another day.
        if (game.People.Concat<Creature>(game.Enemies).Any(c => tiles.Contains(c.Tile) || c.Path.Any(tiles.Contains))) return false;
        neighbor.Stock[Resource.Wood] -= WoodPerHouse;
        neighbor.HouseCount++;
        game.Map.SetOccupied(tiles, true);
        return true;
    }
}
