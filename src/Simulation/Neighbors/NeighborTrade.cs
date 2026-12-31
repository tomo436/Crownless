using Crownless.Simulation.Economy;
using Crownless.Simulation.Time;
using Crownless.Simulation.Trade;
using Crownless.Simulation.World;

namespace Crownless.Simulation.Neighbors;

/// <summary>Trade among the neighbouring villages. Each buys where the good costs least including the journey.</summary>
internal static class NeighborTrade
{
    private const int TripPercentPerDay = 35;

    /// <summary>What a cart holds.</summary>
    private const int CartLoad = 40;
    private const int CartValue = 80;

    /// <summary>Long journeys make goods more expensive, by this share per tile.</summary>
    private const double DistanceCost = 0.001;

    // Number of days food should last, longer before winter.
    private const int DaysOfFood = 14;
    private const int DaysOfFoodForWinter = 22;

    /// <summary>This much gold per resident is kept for food and coal.</summary>
    private const int GoldReservePerHead = 1;

    private static readonly Resource[] Edibles = [Resource.Grain, Resource.Bread, Resource.Meat];
    private static readonly Resource[] Extras = [Resource.Tools, Resource.Salt, Resource.Clothes, Resource.Iron];

    public static void StartDay(GameState game)
    {
        foreach (Neighbor buyer in game.Neighbors)
        {
            if (buyer.IsAbandoned || game.Random.Next(100) >= TripPercentPerDay) continue;

            int targetDays = game.Date.Season == Season.Autumn ? DaysOfFoodForWinter : DaysOfFood;
            int meals = (int)(targetDays * NeighborEconomy.MealsPerDay(buyer)) - NeighborEconomy.CountMeals(buyer);
            if (meals > 0) Buy(game, buyer, Edibles, meals, reserve: 0);
            int coal = NeighborEconomy.CoalForWinter(buyer) - buyer.Stock[Resource.Coal];
            if (coal > 0) Buy(game, buyer, [Resource.Coal], coal, reserve: 0);
            int luxury = NeighborEconomy.GetLuxury(buyer);
            foreach (Resource extra in Extras)
            {
                int missing = (extra == Resource.Iron ? 1 : luxury) * NeighborEconomy.GetUsualStock(extra, buyer.Residents) - buyer.Stock[extra];
                if (missing > 0) Buy(game, buyer, [extra], missing, GoldReservePerHead * buyer.Residents);
            }
        }
    }

    public static double Distance(Neighbor a, Neighbor b) => Math.Sqrt(Math.Pow(a.Center.X - b.Center.X, 2) + Math.Pow(a.Center.Y - b.Center.Y, 2));

    private static void Buy(GameState game, Neighbor buyer, Resource[] choices, int wanted, int reserve)
    {
        var offers = from seller in game.Neighbors
                     where seller != buyer && !seller.IsAbandoned
                     from ware in choices
                     let spare = GetSpare(seller, ware, game.Date)
                     where spare > 0
                     let price = GetPrice(seller, ware, 1) / (ware == Resource.Grain ? 2.0 : 1) * (1 + DistanceCost * Distance(seller, buyer))
                     orderby price, seller.Id
                     select (Seller: seller, Ware: ware, Spare: spare);
        if (offers.FirstOrDefault() is not { Seller: not null } best) return;

        int load = Math.Min(CartLoad, CartValue / Prices.GetBasePrice(best.Ware));
        int amount = Math.Min(Math.Min(wanted, best.Spare), load), gold = buyer.Stock[Resource.Gold] - reserve;
        while (amount > 0 && GetPrice(best.Seller, best.Ware, amount) > gold) amount--;
        if (amount == 0) return;

        int cost = GetPrice(best.Seller, best.Ware, amount);
        buyer.Stock[Resource.Gold] -= cost;
        best.Seller.Stock[Resource.Gold] += cost;
        best.Seller.Stock[best.Ware] -= amount;
        buyer.Stock[best.Ware] += amount;
    }

    private static int GetPrice(Neighbor seller, Resource ware, int amount) =>
        Prices.ToBuy(ware, amount, seller.Stock[ware], NeighborEconomy.GetUsualStock(ware, seller.Residents), GameState.StartingReputation);

    /// <summary>What a village sells to a caravan. It keeps food and coal if it would otherwise face hardship.</summary>
    public static int GetForSale(Neighbor seller, Resource ware, GameDate date) =>
        ware == Resource.Coal || Edibles.Contains(ware) ? Math.Max(0, GetSpare(seller, ware, date)) : seller.Stock[ware];

    /// <summary>What a village can spare without facing hardship itself.</summary>
    private static int GetSpare(Neighbor seller, Resource ware, GameDate date)
    {
        int stock = seller.Stock[ware];
        if (ware == Resource.Coal) return stock - NeighborEconomy.CoalForWinter(seller);
        if (!Edibles.Contains(ware)) return stock - NeighborEconomy.GetUsualStock(ware, seller.Residents);

        // A farming village has to get by until the next harvest.
        int days = seller.Biome == Biome.Grassland ? DaysUntilHarvest(date) : DaysOfFoodForWinter;
        int meals = NeighborEconomy.CountMeals(seller) - (int)(days * NeighborEconomy.MealsPerDay(seller) * 0.75);
        return Math.Min(stock, ware == Resource.Grain ? meals / 2 : meals);
    }

    private static int DaysUntilHarvest(GameDate date)
    {
        int day = (int)(date.Tick % GameDate.TicksPerYear / GameDate.TicksPerDay), harvest = (int)Season.Autumn * GameDate.DaysPerSeason;
        return day < harvest ? harvest - day + 2 : GameDate.DaysPerYear - day + harvest;
    }
}
