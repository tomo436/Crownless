using Crownless.Simulation.Economy;

namespace Crownless.Simulation.Trade;

/// <summary>What goods cost. All numbers are starting values open to balancing.</summary>
public static class Prices
{
    /// <summary>How far buying and selling prices lie above and below the actual value.</summary>
    private const double Margin = 0.15;

    /// <summary>Largest discount or surcharge due to reputation.</summary>
    private const double MaxReputationShare = 0.1;

    private const double MaxScarcity = 2;
    private const double RoundingTolerance = 0.001;

    /// <summary>Price in gold when the good is neither scarce nor abundant.</summary>
    public static int GetBasePrice(Resource resource) => resource switch
    {
        Resource.Wood or Resource.Coal or Resource.Grain or Resource.Bread or Resource.Meat => 1,
        Resource.Stone or Resource.Wool => 2,
        Resource.Iron => 3,
        Resource.Salt => 5,
        Resource.Tools or Resource.Bows => 8,
        Resource.Clothes => 10,
        Resource.Swords => 14,
        _ => throw new ArgumentOutOfRangeException(nameof(resource)),
    };

    /// <summary>How much changes hands at once. Cheap goods are traded in larger amounts.</summary>
    public static int GetLot(Resource resource) => GetBasePrice(resource) switch
    {
        <= 2 => 10,
        <= 5 => 5,
        _ => 1,
    };

    /// <summary>What the buyer pays. Every item makes the good scarcer for the seller and thus more expensive.</summary>
    /// <param name="stock">Supply of the trading partner.</param>
    /// <param name="usual">Supply at which the base price applies.</param>
    internal static int ToBuy(Resource resource, int amount, int stock, int usual, float reputation)
    {
        double value = Enumerable.Range(0, amount).Sum(i => GetScarcity(stock - i, usual)) * GetBasePrice(resource);
        return (int)Math.Ceiling(value * (1 + Margin) * (1 - GetReputationShare(reputation)) - RoundingTolerance);
    }

    /// <summary>What the trading partner pays. The price drops with every item.</summary>
    internal static int ToSell(Resource resource, int amount, int stock, int usual, float reputation)
    {
        double value = Enumerable.Range(1, amount).Sum(i => GetScarcity(stock + i, usual)) * GetBasePrice(resource);
        return (int)Math.Floor(value * (1 - Margin) * (1 + GetReputationShare(reputation)) + RoundingTolerance);
    }

    /// <summary>Twice the base price without supply, half of it from twice the usual supply on.</summary>
    private static double GetScarcity(int stock, int usual) =>
        Math.Clamp(Math.Pow(MaxScarcity, 1 - (double)stock / usual), 1 / MaxScarcity, MaxScarcity);

    private static double GetReputationShare(float reputation) =>
        (reputation - GameState.StartingReputation) / GameState.StartingReputation * MaxReputationShare;
}
