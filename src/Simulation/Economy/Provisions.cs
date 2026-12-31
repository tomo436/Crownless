using Crownless.Simulation.Combat;
using Crownless.Simulation.People;
using Crownless.Simulation.Time;

namespace Crownless.Simulation.Economy;

/// <summary>How much the village consumes and how long the supplies last.</summary>
public static class Provisions
{
    private const int BaseCoal = 20;
    private const int CoalPerPerson = 5;

    /// <summary>Coal for a whole winter. The more people need warmth, the bigger the fire has to be.</summary>
    public static int CoalForWinter(int residents) => BaseCoal + CoalPerPerson * residents;

    public static float DaysOfCoal(GameState game) =>
        game.Stock[Resource.Coal] * (float)GameDate.DaysPerSeason / CoalForWinter(game.Residents.Count);

    public static float DaysOfFood(GameState game) =>
        game.Residents.Count == 0 ? 0 : game.Stock.Food / (Needs.MealsPerDay * CountPortions(game));

    /// <summary>Number of portions the village needs. Unpaid soldiers eat twice as much, captives eat too.</summary>
    public static int CountPortions(GameState game) => game.Residents.Count + game.Captives.Count(c => c is { IsOurs: false, CampaignId: 0 }) + game.Residents.Count(r => r.Soldier != SoldierKind.None && !r.IsPaid);

    internal static int TicksPerCoal(int residents) => Math.Max(1, GameDate.TicksPerSeason / CoalForWinter(residents));
}
