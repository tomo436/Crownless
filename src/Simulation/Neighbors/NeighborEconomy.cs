using Crownless.Simulation.Economy;
using Crownless.Simulation.People;
using Crownless.Simulation.Time;
using Crownless.Simulation.World;

namespace Crownless.Simulation.Neighbors;

/// <summary>
/// Work and consumption of a neighbouring village, summarised once a day. It consumes food and coal like the player's village.
/// All other numbers are starting values open to balancing.
/// </summary>
internal static class NeighborEconomy
{
    /// <summary>Share of the residents who work.</summary>
    private const double WorkingShare = 0.6;

    /// <summary>Everything is slower without tools.</summary>
    private const double WithoutTools = 0.75;

    private const double GrainPerHead = 18;
    private const int BreadPerGrain = 2;
    private const double HarvestLabor = 0.5;
    private const int MinHarvestPercent = 50;
    private const int MaxHarvestPercent = 130;

    // Consumption per resident and day.
    private const double SaltPerHead = 1 / 30.0;
    private const double ToolsPerHead = 0.5 / GameDate.DaysPerYear;
    private const double ClothesPerHead = 0.5 / GameDate.DaysPerSeason;

    /// <summary>Usual supplies per resident. Above this a good becomes cheap, below it expensive.</summary>
    private static readonly Dictionary<Resource, double> UsualPerHead = new()
    {
        [Resource.Wood] = 3, [Resource.Coal] = 3, [Resource.Grain] = 4, [Resource.Bread] = 6, [Resource.Meat] = 4,
        [Resource.Stone] = 1, [Resource.Iron] = 0.5, [Resource.Tools] = 0.3, [Resource.Swords] = 0.06, [Resource.Bows] = 0.1,
        [Resource.Salt] = 0.5, [Resource.Clothes] = 0.3, [Resource.Wool] = 0.3,
    };

    private const int MinUsualStock = 3;

    /// <summary>From this much gold per resident a village treats itself to more. Otherwise all gold would pile up in the desert.</summary>
    private const int RichGoldPerHead = 5;
    private const int RichFactor = 3;

    /// <summary>A village works for sale up to this multiple of the usual supplies.</summary>
    private const double ExportStock = 2.5;

    /// <summary>What a village produces to sell.</summary>
    private static readonly Dictionary<Biome, Resource[]> Exports = new()
    {
        [Biome.Grassland] = [Resource.Wood, Resource.Bows],
        [Biome.Mountains] = [Resource.Tools, Resource.Iron, Resource.Stone, Resource.Swords],
        [Biome.Snow] = [Resource.Clothes],
        [Biome.Desert] = [Resource.Gold, Resource.Salt],
    };

    /// <summary>What villages in this biome are known for.</summary>
    public static (IReadOnlyList<Resource> Sells, IReadOnlyList<Resource> Needs) GetWares(Biome biome) => biome switch
    {
        Biome.Grassland => ([Resource.Wood, Resource.Grain, Resource.Bread], [Resource.Tools, Resource.Salt]),
        Biome.Mountains => ([Resource.Stone, Resource.Iron, Resource.Tools], [Resource.Grain, Resource.Meat]),
        Biome.Snow => ([Resource.Meat, Resource.Clothes], [Resource.Bread, Resource.Coal]),
        Biome.Desert => ([Resource.Gold, Resource.Salt], [Resource.Wood, Resource.Bread, Resource.Clothes]),
        _ => throw new ArgumentOutOfRangeException(nameof(biome)),
    };

    /// <summary>How much more salt, tools and clothing a village buys and consumes when it is rich.</summary>
    public static int GetLuxury(Neighbor neighbor) => neighbor.Stock[Resource.Gold] >= RichGoldPerHead * neighbor.Residents ? RichFactor : 1;

    public static int GetUsualStock(Resource resource, int residents) => Math.Max(MinUsualStock, (int)(UsualPerHead[resource] * residents));

    public static double MealsPerDay(Neighbor neighbor) => Needs.MealsPerDay * neighbor.Residents;

    /// <summary>All food counted in meals, including grain not yet baked.</summary>
    public static int CountMeals(Neighbor neighbor) => neighbor.Stock.Food + neighbor.Stock[Resource.Grain] * BreadPerGrain;

    public static double DaysOfFood(Neighbor neighbor) => neighbor.IsAbandoned ? 0 : CountMeals(neighbor) / MealsPerDay(neighbor);

    /// <summary>Winters are mild in the desert and especially hard in the snow.</summary>
    public static int CoalForWinter(Neighbor neighbor) => (int)(Provisions.CoalForWinter(neighbor.Residents) * neighbor.Biome switch
    {
        Biome.Snow => 1.3,
        Biome.Desert => 0.3,
        _ => 1,
    });

    /// <summary>Supplies at the start of the game, in spring and thus long before the next harvest.</summary>
    public static void Stockpile(Neighbor neighbor, GameRandom random)
    {
        // They weave their own wool at once.
        foreach (Resource resource in UsualPerHead.Keys.Where(r => r != Resource.Wool))
        {
            neighbor.Stock[resource] = GetUsualStock(resource, neighbor.Residents) * random.Next(50, 151) / 100;
        }
        if (neighbor.Biome == Biome.Grassland) neighbor.Stock[Resource.Grain] += 8 * neighbor.Residents;
        neighbor.Stock[Resource.Gold] = 4 * neighbor.Residents;
        neighbor.Harvest = PickHarvest(random);
    }

    public static float PickHarvest(GameRandom random) => random.Next(MinHarvestPercent, MaxHarvestPercent + 1) / 100f;

    public static void Work(Neighbor neighbor, GameDate date, GameRandom random)
    {
        Stock stock = neighbor.Stock;
        double labor = neighbor.Residents * WorkingShare;
        if (stock[Resource.Tools] == 0) labor *= WithoutTools;

        if (neighbor.Biome == Biome.Grassland && date.Season == Season.Autumn)
        {
            stock[Resource.Grain] += Round(neighbor.Residents * GrainPerHead * neighbor.Harvest / GameDate.DaysPerSeason, random);
            labor *= 1 - HarvestLabor;
        }

        double meals = MealsPerDay(neighbor);
        Produce(Resource.Bread, (int)(6 * meals), 10);
        // Game is scarce, so hunting feeds only a limited number of people.
        double game = GetGamePerDay(neighbor.Biome) * (date.Season == Season.Winter ? 0.67 : 1);
        if (DaysOfFood(neighbor) < 30) Produce(Resource.Meat, stock[Resource.Meat] + (int)Math.Ceiling(game), 4, game);
        Produce(Resource.Wood, GetUsualStock(Resource.Wood, neighbor.Residents), GetWoodRate(neighbor.Biome));
        Produce(Resource.Coal, (int)(CoalForWinter(neighbor) * GetCoalShare(neighbor.Biome)), 6);

        Resource[] exports = Exports[neighbor.Biome];
        for (int i = 0; i < exports.Length; i++)
        {
            Resource ware = exports[i];
            // There is never enough gold, but at some point enough of everything else.
            int target = ware == Resource.Gold ? int.MaxValue : (int)(GetUsualStock(ware, neighbor.Residents) * ExportStock);
            Produce(ware, target, GetExportRate(ware, neighbor.Biome), labor / (exports.Length - i) * GetExportRate(ware, neighbor.Biome));
        }

        // Uses labour and raw materials until the target amount is in storage.
        void Produce(Resource resource, int target, double perWorker, double most = double.MaxValue)
        {
            double wanted = Math.Min(Math.Min((double)target - stock[resource], most), labor * perWorker);
            if (wanted <= 0) return;
            int amount = Round(wanted, random);
            (Goods input, int output, int coal) = GetRecipe(resource);
            if (input.Amount > 0) amount = Math.Min(amount, stock[input.Resource] / input.Amount * output);
            if (coal > 0) amount = Math.Min(amount, Math.Max(0, stock[Resource.Coal] - CoalForWinter(neighbor) / 2) / coal);
            if (amount == 0) return;

            if (input.Amount > 0) stock[input.Resource] -= (amount + output - 1) / output * input.Amount;
            stock[Resource.Coal] -= amount * coal;
            stock[resource] += amount;
            labor -= amount / perWorker;
        }
    }

    /// <returns>Share of residents who had nothing to eat today, and whether the village is freezing.</returns>
    public static (double Hungry, bool IsFreezing) Consume(Neighbor neighbor, GameDate date, GameRandom random)
    {
        Stock stock = neighbor.Stock;
        int luxury = GetLuxury(neighbor);
        int needed = Round(MealsPerDay(neighbor), random), eaten = 0;
        while (eaten < needed && stock.TryTakeMeal()) eaten++;

        TakeUpTo(Resource.Salt, SaltPerHead);
        TakeUpTo(Resource.Tools, ToolsPerHead);
        if (date.Season != Season.Winter) return (needed == 0 ? 0 : 1 - eaten / (double)needed, false);

        TakeUpTo(Resource.Clothes, ClothesPerHead);
        int coal = Round(CoalForWinter(neighbor) / (double)GameDate.DaysPerSeason, random);
        int burned = Math.Min(coal, stock[Resource.Coal]);
        stock[Resource.Coal] -= burned;
        // Wood is burned if need be.
        int wood = Math.Min(coal - burned, stock[Resource.Wood]);
        stock[Resource.Wood] -= wood;
        return (needed == 0 ? 0 : 1 - eaten / (double)needed, burned + wood < coal);

        void TakeUpTo(Resource resource, double perHead) =>
            stock[resource] -= Math.Min(stock[resource], Round(neighbor.Residents * perHead * luxury, random));
    }

    /// <summary>Rounds up or down at random so that nothing is lost on average.</summary>
    public static int Round(double value, GameRandom random) => (int)Math.Floor(value + random.Next(1000) / 1000.0);

    private static (Goods Input, int Output, int Coal) GetRecipe(Resource resource) => resource switch
    {
        Resource.Bread => (new Goods(Resource.Grain, 1), BreadPerGrain, 0),
        Resource.Coal => (new Goods(Resource.Wood, 1), 2, 0),
        Resource.Tools => (new Goods(Resource.Iron, 1), 1, 1),
        Resource.Swords => (new Goods(Resource.Iron, 2), 1, 2),
        Resource.Bows => (new Goods(Resource.Wood, 4), 1, 0),
        _ => (default, 1, 0),
    };

    /// <summary>Most meat the surroundings yield per day.</summary>
    private static double GetGamePerDay(Biome biome) => biome switch
    {
        Biome.Snow => 22,
        Biome.Grassland => 8,
        Biome.Mountains => 6,
        _ => 6,
    };

    /// <summary>How much of its own winter need a village produces. Farmers have coal to spare, in the snow it is scarce.</summary>
    private static double GetCoalShare(Biome biome) => biome switch
    {
        Biome.Grassland => 1.8,
        Biome.Snow => 0.7,
        _ => 1.2,
    };

    private static double GetWoodRate(Biome biome) => biome switch
    {
        Biome.Desert => 1,
        Biome.Snow => 3,
        Biome.Mountains => 4,
        _ => 6,
    };

    // Items per worker and day.
    private static double GetExportRate(Resource resource, Biome biome) => resource switch
    {
        Resource.Wood => GetWoodRate(biome),
        Resource.Stone => 5,
        Resource.Iron => 3,
        Resource.Salt => 1.5,
        Resource.Tools or Resource.Bows => 1,
        Resource.Swords => 0.7,
        Resource.Clothes => 0.6,
        _ => 0.4,
    };
}
