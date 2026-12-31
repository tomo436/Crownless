using Crownless.Simulation.Economy;
using Crownless.Simulation.People;
using Crownless.Simulation.Recruiting;
using Crownless.Simulation.Time;
using Crownless.Simulation.World;

namespace Crownless.Simulation.Trade;

/// <summary>Makes merchants come, trade by the fire and move on again.</summary>
internal static class MerchantBehavior
{
    public const int FirstArrivalTick = 6 * GameDate.TicksPerDay;

    private const int StayTicks = 2 * GameDate.TicksPerDay;
    private const int MinDaysBetween = 5;
    private const int MaxDaysBetween = 9;

    // Distances from the village square in tiles.
    private const int MinArrival = 24;
    private const int MaxArrival = 34;

    private const int MinGold = 60;
    private const int MaxGold = 120;

    /// <summary>Supply at which a merchant asks the base price.</summary>
    internal static int GetUsualStock(Resource resource) => resource switch
    {
        Resource.Wood or Resource.Coal or Resource.Bread => 40,
        Resource.Grain or Resource.Meat or Resource.Stone => 30,
        Resource.Wool => 20,
        Resource.Iron => 15,
        Resource.Salt => 10,
        Resource.Clothes => 6,
        Resource.Tools => 4,
        Resource.Swords or Resource.Bows => 3,
        _ => throw new ArgumentOutOfRangeException(nameof(resource)),
    };

    /// <summary>Nobody travels in winter.</summary>
    public static void StartDay(GameState game)
    {
        if (game.Merchant is null && game.Date.Season != Season.Winter && game.Date.Tick >= game.NextMerchantTick) TryArrive(game);
    }

    public static void Advance(GameState game)
    {
        if (game.Merchant is not { } merchant) return;
        Resident person = merchant.Person;
        if (person.NextTile is not null)
        {
            if (!Movement.Advance(person)) return;
            if (person.NextTile is not null) Movement.BeginStep(game.Map, person);
            else if (merchant.IsLeaving) Remove(game);
            else StartTrading(game, merchant);
            return;
        }

        // If the merchant stands still on the way, the path was built over.
        bool isDone = merchant.IsTrading && (game.Date.Tick >= merchant.LeavesTick || game.Date.Season == Season.Winter);
        if (merchant.IsLeaving || isDone) Leave(game, merchant);
        else if (!merchant.IsTrading && !TryWalkToFire(game, person)) Leave(game, merchant);
        else if (!merchant.IsTrading && person.NextTile is null) StartTrading(game, merchant);
    }

    internal static void TryArrive(GameState game)
    {
        if (StrangerBehavior.FindPlace(game, MinArrival, MaxArrival) is not { } entry) return;
        var merchant = new Merchant { Person = StartingVillage.CreatePerson(game, entry) };
        if (!TryWalkToFire(game, merchant.Person)) return;

        foreach (Resource resource in Merchant.Wares)
        {
            // Merchants only buy wool, because every village shears its own sheep.
            if (resource == Resource.Wool) continue;
            // Salt and clothing are not available anywhere else, so the merchant always carries some.
            int usual = GetUsualStock(resource);
            int least = resource is Resource.Salt or Resource.Clothes ? usual / 2 : 0;
            merchant.Stock[resource] = game.Random.Next(least, usual * 3 / 2 + 1);
        }
        merchant.Stock[Resource.Gold] = game.Random.Next(MinGold, MaxGold + 1);
        game.Merchant = merchant;
    }

    /// <summary>The next offer where the village buys.</summary>
    public static Deal GetPurchase(GameState game, Merchant merchant, Resource resource)
    {
        int stock = merchant.Stock[resource];
        int amount = Math.Min(Prices.GetLot(resource), stock);
        return new Deal(resource, amount, Prices.ToBuy(resource, amount, stock, GetUsualStock(resource), game.Reputation));
    }

    /// <summary>The next offer where the village sells. The merchant only takes what they can pay for.</summary>
    public static Deal GetSale(GameState game, Merchant merchant, Resource resource)
    {
        for (int amount = Math.Min(Prices.GetLot(resource), game.Stock[resource]); amount > 0; amount--)
        {
            int price = Prices.ToSell(resource, amount, merchant.Stock[resource], GetUsualStock(resource), game.Reputation);
            if (price == 0) break;
            if (price <= merchant.Stock[Resource.Gold]) return new Deal(resource, amount, price);
        }
        return new Deal(resource, 0, 0);
    }

    public static bool TryBuy(GameState game, Resource resource)
    {
        if (game.Merchant is not { IsTrading: true } merchant || GetPurchase(game, merchant, resource) is not { Amount: > 0 } deal) return false;
        return TryExchange(game.Stock, merchant.Stock, deal);
    }

    public static bool TrySell(GameState game, Resource resource)
    {
        if (game.Merchant is not { IsTrading: true } merchant || GetSale(game, merchant, resource) is not { Amount: > 0 } deal) return false;
        return TryExchange(merchant.Stock, game.Stock, deal);
    }

    private static bool TryExchange(Stock buyer, Stock seller, Deal deal)
    {
        if (!buyer.TryTake(new Goods(Resource.Gold, deal.Price))) return false;
        seller[Resource.Gold] += deal.Price;
        seller[deal.Resource] -= deal.Amount;
        buyer[deal.Resource] += deal.Amount;
        return true;
    }

    private static void StartTrading(GameState game, Merchant merchant)
    {
        ResidentBehavior.Stop(merchant.Person);
        merchant.IsTrading = true;
        merchant.LeavesTick = game.Date.Tick + StayTicks;
        game.AddNews(new MerchantArrived(merchant.Person.Name, merchant.Person.IsFemale));
    }

    private static void Leave(GameState game, Merchant merchant)
    {
        merchant.IsTrading = false;
        merchant.IsLeaving = true;
        // Without a way out the envoy simply disappears.
        if (StrangerBehavior.FindPlace(game, MinArrival, MaxArrival) is not { } exit || !Movement.TryStart(game, merchant.Person, [exit])) Remove(game);
    }

    private static void Remove(GameState game)
    {
        game.Merchant = null;
        game.NextMerchantTick = game.Date.Tick + game.Random.Next(MinDaysBetween, MaxDaysBetween + 1) * GameDate.TicksPerDay;
    }

    private static bool TryWalkToFire(GameState game, Resident person) => Movement.TryStart(game, person,
        game.Map.Structures.Where(s => s.Kind == StructureKind.Campfire).SelectMany(s => s.AccessTiles).ToList());
}
