using Crownless.Simulation.Time;
using Crownless.Simulation.World;

namespace Crownless.Simulation.Economy;

/// <summary>The farming year: sow in spring, let grow in summer, harvest in autumn.</summary>
internal static class Farming
{
    /// <summary>After this, sowing is no longer worthwhile.</summary>
    private const int LastSowingDayInSummer = 3;

    public static bool CanSow(GameDate date) =>
        date.Season == Season.Spring || (date.Season == Season.Summer && date.DayOfSeason <= LastSowingDayInSummer);

    public static bool NeedsWork(FieldState field, GameDate date) =>
        field == FieldState.Ripe || (field == FieldState.Fallow && CanSow(date));

    /// <summary>Everything sown is ripe on the first day of autumn, the rest freezes on the first day of winter.</summary>
    public static void StartSeason(WorldMap map, Season season)
    {
        foreach (FieldState[] fields in map.Structures.Select(s => s.Fields))
        {
            for (int i = 0; i < fields.Length; i++)
            {
                if (season == Season.Autumn && fields[i] == FieldState.Sown) fields[i] = FieldState.Ripe;
                else if (season == Season.Winter) fields[i] = FieldState.Fallow;
            }
        }
    }
}
