using Crownless.Simulation.Combat;
using Crownless.Simulation.People;
using Crownless.Simulation.Time;
using Crownless.Simulation.World;

namespace Crownless.Simulation.Economy;

/// <summary>How much the village consumes and how long the supplies last.</summary>
public static class Provisions
{
    private const int BaseCoal = 20;
    private const int CoalPerPerson = 5;

    /// <summary>Coal for a whole winter. The more people need warmth, the bigger the fire has to be.</summary>
    public static int CoalForWinter(int residents) => BaseCoal + CoalPerPerson * residents;

    /// <summary>Coal this village needs for a whole winter, 0 in the desert.</summary>
    public static int CoalForWinter(GameState game) => CoalForWinter(game, game.Residents.Count);

    /// <param name="residents">Number of people the village would have.</param>
    public static int CoalForWinter(GameState game, int residents) => (int)(CoalForWinter(residents) * Climate.GetHeating(game.Climate));

    /// <summary>Infinite where no fire is needed.</summary>
    public static float DaysOfCoal(GameState game) =>
        CoalForWinter(game) is var needed and > 0 ? game.Stock[Resource.Coal] * (float)GameDate.DaysPerSeason / needed : float.PositiveInfinity;

    public static float DaysOfFood(GameState game) =>
        game.Residents.Count == 0 ? 0 : game.Stock.Food / (Needs.MealsPerDay * CountPortions(game));

    /// <summary>Number of portions the village needs. Unpaid soldiers eat twice as much, two children share one portion, captives eat too.</summary>
    public static int CountPortions(GameState game) => game.Residents.Count - game.Residents.Count(r => r.IsChild) / 2 + game.Captives.Count(c => c is { IsOurs: false, CampaignId: 0 }) + game.Residents.Count(r => r.Soldier != SoldierKind.None && !r.IsPaid);

    internal static int TicksPerCoal(GameState game) => Math.Max(1, GameDate.TicksPerSeason / Math.Max(1, CoalForWinter(game)));
}
