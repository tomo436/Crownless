using Crownless.Simulation.Combat;
using Crownless.Simulation.People;
using Crownless.Simulation.Time;
using Crownless.Simulation.World;

namespace Crownless.Simulation.Disasters;

/// <summary>Epidemics: how they break out, spread and end. All numbers are starting values open to balancing.</summary>
internal static class DiseaseBehavior
{
    /// <summary>Before this year nobody falls ill, so that new villages can settle in.</summary>
    private const int FirstYear = 3;

    // Outbreak, per day and in ten thousandths
    private const int ChancePerResident = 2;
    private const int MaxChance = 80;
    private const int WinterFactor = 2;

    /// <summary>Whoever sleeps in the open falls ill more easily.</summary>
    private const float CrowdedFactor = 1.5f;
    private const int FirstCases = 2;

    // Course of the illness
    private const int SickDays = 5;
    private const int SickDaysSpread = 2;
    private const float HealthLoss = 60f;
    private const float FrailFactor = 1.2f;
    private const float SicklyFactor = 1.5f;
    private const int FrailAge = 60;
    private const long ImmunityTicks = 3L * GameDate.TicksPerYear;

    /// <summary>How many people an ill person would infect in a day if nobody was immune.</summary>
    private const double InfectionsPerDay = 0.26;

    // Care by a healer, per visit
    public const float CareHealth = 10f;
    private const int CareTicks = 120;

    public static void StartDay(GameState game)
    {
        if (game.Residents.Any(r => r.IsSick))
        {
            Spread(game);
            return;
        }
        if (game.IsEpidemic)
        {
            game.IsEpidemic = false;
            game.AddNews(new EpidemicOver(game.EpidemicDeaths));
        }
        if (!game.HasDisasters || game.Date.Year < FirstYear || game.Fate.Next(10_000) >= GetOutbreakChance(game)) return;
        Break(game);
    }

    /// <summary>In ten thousandths per day.</summary>
    public static int GetOutbreakChance(GameState game)
    {
        float chance = Math.Min(MaxChance, ChancePerResident * game.Villagers);
        if (game.Date.Season == Season.Winter) chance *= WinterFactor;
        if (game.Villagers > game.Housing) chance *= CrowdedFactor;
        return (int)chance;
    }

    public static void Break(GameState game)
    {
        Resident[] victims = game.Residents.Where(r => IsSusceptible(game, r)).ToArray();
        if (victims.Length == 0) return;
        game.Fate.Shuffle(victims);
        foreach (Resident victim in victims.Take(FirstCases)) Infect(game, victim);
        game.IsEpidemic = true;
        game.EpidemicDeaths = 0;
        game.AddNews(new EpidemicStarted(victims[0].Name));
    }

    /// <summary>Lies by the fire until recovered.</summary>
    public static void Infect(GameState game, Resident resident)
    {
        resident.SickTicks = game.Fate.Next(SickDays - SickDaysSpread, SickDays + SickDaysSpread + 1) * GameDate.TicksPerDay;
        if (resident.SquadId != 0) SquadBehavior.Remove(resident);
        if (resident.Soldier == SoldierKind.None) resident.EmployerId = null;
        if (resident.Activity is not (Activity.Talking or Activity.GoingToTalk)) ResidentBehavior.Release(resident);
    }

    /// <summary>One tick closer to recovery.</summary>
    /// <returns>Health lost in this tick.</returns>
    public static float Suffer(Resident resident, GameDate date)
    {
        if (!resident.IsSick) return 0;
        resident.SickTicks--;
        if (!resident.IsSick) resident.ImmuneUntilTick = date.Tick + ImmunityTicks;
        bool isFrail = resident.IsChild || resident.AgeAt(date) >= FrailAge;
        return HealthLoss / (SickDays * GameDate.TicksPerDay) * (isFrail ? FrailFactor : 1f) * (resident.Traits.Contains(Trait.Sickly) ? SicklyFactor : 1f);
    }

    /// <summary>The one in the worst condition whom nobody is caring for yet.</summary>
    public static Resident? FindPatient(GameState game, Resident healer) => game.Residents
        .Where(r => r != healer && NeedsCare(r) && !game.Residents.Any(o => o != healer && o.Task.Kind == TaskKind.Heal && o.Task.StructureId == r.Id))
        .OrderBy(r => r.Health).ThenBy(r => r.Id).FirstOrDefault();

    public static bool NeedsCare(Resident resident) => !resident.IsFit && !resident.IsTravelling && resident.CampaignId == 0;

    public static void Care(Resident patient)
    {
        patient.Health = Needs.Clamp(patient.Health + CareHealth);
        if (patient.IsSick) patient.SickTicks = Math.Max(1, patient.SickTicks - CareTicks);
    }

    private static void Spread(GameState game)
    {
        int sick = game.Residents.Count(r => r.IsSick && !IsAway(r)), people = game.Residents.Count(r => !IsAway(r));
        if (sick == 0) return;
        double chance = 1 - Math.Pow(1 - Math.Min(1, InfectionsPerDay / people), sick);
        foreach (Resident resident in game.Residents.Where(r => IsSusceptible(game, r)).ToList())
        {
            if (game.Fate.Next(10_000) < chance * 10_000) Infect(game, resident);
        }
    }

    private static bool IsSusceptible(GameState game, Resident resident) =>
        !resident.IsSick && !IsAway(resident) && resident.Health > 0 && resident.ImmuneUntilTick <= game.Date.Tick;

    private static bool IsAway(Resident resident) => resident.CaravanId != 0 || resident.CampaignId != 0;
}
