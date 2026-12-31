using Crownless.Simulation.Economy;
using Crownless.Simulation.Neighbors;
using Crownless.Simulation.Time;

namespace Crownless.Simulation.Trade;

/// <summary>Trades the cargo of a caravan for gold and goods. Also used for the estimate before departure.</summary>
internal static class CaravanTrade
{
    private const float ValuePerPoint = 25;
    private const float MaxTradePoints = 6;
    private const float GiftValuePerPoint = 6;
    private const float MaxGiftPoints = 20;

    /// <summary>Nobody forgets food given in times of need.</summary>
    private const int HungerFactor = 3;

    /// <summary>
    /// Sells and buys alternately in small amounts. That way even a village with little gold gets its goods,
    /// because it immediately earns something back for its own.
    /// </summary>
    public static CaravanResult Exchange(Neighbor village, CaravanPlan plan, Stock cargo, GameDate date, float standing)
    {
        // Some of it may have been eaten on the way.
        Dictionary<Resource, int> offered = plan.Load.ToDictionary(g => g.Resource, g => Math.Min(g.Amount, cargo[g.Resource]));
        Dictionary<Resource, int> wanted = plan.Purchases.ToDictionary(g => g.Resource, g => g.Amount);
        Dictionary<Resource, int> sold = [], bought = [];
        int earned = 0, spent = 0, capacity = plan.Carriers * Caravan.LoadPerCarrier;

        if (plan.IsGift)
        {
            foreach ((Resource resource, int amount) in offered) Move(cargo, village.Stock, resource, amount, sold);
            offered.Clear();
        }
        bool goesOn = true;
        while (goesOn)
        {
            goesOn = false;
            foreach (Resource resource in offered.Keys.ToList()) goesOn |= TrySell(resource);
            foreach (Resource resource in wanted.Keys.ToList()) goesOn |= TryBuy(resource);
        }
        return new CaravanResult(ToList(sold), ToList(bought), earned, spent);

        bool TrySell(Resource resource)
        {
            for (int amount = Math.Min(Prices.GetLot(resource), offered[resource]); amount > 0; amount--)
            {
                int price = Prices.ToSell(resource, amount, village.Stock[resource], NeighborEconomy.GetUsualStock(resource, village.Residents), standing);
                if (price == 0) return false;
                if (!village.Stock.TryTake(new Goods(Resource.Gold, price))) continue;
                cargo[Resource.Gold] += price;
                earned += price;
                offered[resource] -= amount;
                Move(cargo, village.Stock, resource, amount, sold);
                return true;
            }
            return false;
        }

        bool TryBuy(Resource resource)
        {
            int most = Math.Min(Prices.GetLot(resource), wanted[resource]);
            most = Math.Min(Math.Min(most, NeighborTrade.GetForSale(village, resource, date)), capacity - CountLoad(cargo));
            for (int amount = most; amount > 0; amount--)
            {
                int price = Prices.ToBuy(resource, amount, village.Stock[resource], NeighborEconomy.GetUsualStock(resource, village.Residents), standing);
                if (!cargo.TryTake(new Goods(Resource.Gold, price))) continue;
                village.Stock[Resource.Gold] += price;
                spent += price;
                wanted[resource] -= amount;
                Move(village.Stock, cargo, resource, amount, bought);
                return true;
            }
            return false;
        }
    }

    /// <summary>Points for the relationship. Has to be asked before the trade, because afterwards the village lacks nothing.</summary>
    public static float GetGiftPoints(Neighbor village, IReadOnlyList<Goods> gifts)
    {
        float value = gifts.Sum(g =>
            Prices.ToSell(g.Resource, g.Amount, village.Stock[g.Resource], NeighborEconomy.GetUsualStock(g.Resource, village.Residents), GameState.StartingReputation)
            * (village.IsHungry && (g.Resource is Resource.Grain or Resource.Bread or Resource.Meat) ? HungerFactor : 1f));
        return Math.Min(value / GiftValuePerPoint, MaxGiftPoints);
    }

    public static float GetTradePoints(CaravanResult result) => Math.Min((result.Earned + result.Spent) / ValuePerPoint, MaxTradePoints);

    /// <summary>Gold is small and does not count.</summary>
    public static int CountLoad(Stock cargo) => cargo.Contents.Where(g => g.Resource != Resource.Gold).Sum(g => g.Amount);

    private static void Move(Stock from, Stock to, Resource resource, int amount, Dictionary<Resource, int> total)
    {
        from[resource] -= amount;
        to[resource] += amount;
        total[resource] = total.GetValueOrDefault(resource) + amount;
    }

    private static List<Goods> ToList(Dictionary<Resource, int> amounts) =>
        amounts.Where(a => a.Value > 0).OrderBy(a => a.Key).Select(a => new Goods(a.Key, a.Value)).ToList();
}
