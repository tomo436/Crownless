using Crownless.Simulation.Economy;
using Crownless.Simulation.Time;
using Crownless.Simulation.World;

namespace Crownless.Simulation.Disasters;

/// <summary>Droughts in summer and snowstorms in winter. All numbers are starting values open to balancing.</summary>
internal static class WeatherBehavior
{
    private const int FirstYear = 2;

    /// <summary>In the open the storm cools twice as fast, and the fire burns twice as much.</summary>
    public const float StormCooling = 2f;
    public const int StormFuel = 2;

    public const int StormTicks = 2 * GameDate.TicksPerDay;
    private const int WarningDays = 1;

    // Not on the first day, because the storm is announced the day before.
    private const int FirstStormDay = 3;
    private const int LastStormDay = 8;

    /// <summary>Fields this close to a well are watered.</summary>
    public const int WellRange = 12;

    /// <summary>Percentage of the harvest that remains in a drought without a well.</summary>
    private const int DroughtPercent = 70;

    /// <summary>Whoever has to fetch water from afar in the desert heat needs more food.</summary>
    public const float ThirstFactor = 1.5f;

    public static void StartDay(GameState game)
    {
        GameDate date = game.Date;
        if (date.DayOfSeason == 1 && game.HasDisasters)
        {
            if (date.Season == Season.Summer && date.Year >= FirstYear && game.Fate.Next(100) < GetDroughtPercent(game.Climate))
            {
                game.DroughtYear = date.Year;
                game.AddNews(new DroughtStarted());
            }
            // In the snow the very first winter can bring a storm.
            if (date.Season == Season.Winter && (date.Year >= FirstYear || game.Climate == Biome.Snow) && game.Fate.Next(100) < GetStormPercent(game.Climate))
            {
                game.StormTick = date.Tick + game.Fate.Next(FirstStormDay - 1, LastStormDay) * GameDate.TicksPerDay;
            }
        }
        if (game.StormTick != 0 && date.Tick == game.StormTick - WarningDays * GameDate.TicksPerDay) game.AddNews(new StormIsNear());
        if (game.StormTick != 0 && date.Tick == game.StormTick) game.AddNews(new StormStarted(StormTicks / GameDate.TicksPerDay));
    }

    /// <summary>What a field yields this year, given its soil, the weather and water nearby.</summary>
    public static int GetGrain(GameState game, Structure farm, int best)
    {
        bool hasWell = FireBehavior.HasWell(game, farm.Position, WellRange);
        int grain = best * GetFertility(game.Map.GetBiome(farm.Position), hasWell) / 100;
        return Math.Max(1, game.DroughtYear == game.Date.Year && !hasWell ? grain * DroughtPercent / 100 : grain);
    }

    /// <summary>Percentage of the harvest in good grassland. Desert soil only needs water.</summary>
    public static int GetFertility(Biome biome, bool hasWell) => biome switch
    {
        Biome.Snow => 60,
        Biome.Desert => hasWell ? 60 : 40,
        Biome.Mountains => 0,
        _ => 100,
    };

    private static int GetDroughtPercent(Biome climate) => climate switch
    {
        Biome.Desert => 50,
        Biome.Snow => 0,
        _ => 20,
    };

    private static int GetStormPercent(Biome climate) => climate switch
    {
        Biome.Desert => 0,
        Biome.Snow => 80,
        _ => 30,
    };
}
