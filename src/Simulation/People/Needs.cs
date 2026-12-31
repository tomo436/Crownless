using Crownless.Simulation.Disasters;
using Crownless.Simulation.Time;
using Crownless.Simulation.World;

namespace Crownless.Simulation.People;

/// <summary>What acts on everyone in the village alike.</summary>
/// <param name="IsThirsty">Desert drought without a well.</param>
/// <param name="Solace">Share of the people who find a seat in a chapel, from 0 to 1.</param>
internal readonly record struct Surroundings(GameDate Date, Biome Climate = Biome.Grassland, bool IsStorm = false, bool IsThirsty = false, float Solace = 0);

/// <summary>Changes hunger, warmth, health and contentment with every tick.</summary>
internal static class Needs
{
    public const float MealValue = 50f;
    public const float MealsPerDay = Resident.MaxNeed / DaysUntilHungry / MealValue;

    // Starting values open to balancing, given in days.
    private const float DaysUntilHungry = 3f;
    private const float DaysToStarve = 5f;
    private const float DaysToFreeze = 2f;
    private const float DaysToHeal = 7f;

    private const float CoolingPerTick = 0.15f;
    private const float FireWarmthPerTick = 1f;
    private const float SunWarmthPerTick = 0.1f;
    private const float ContentmentPerTick = 0.05f;
    private const float HomelessPenalty = 25f;
    private const float WellAbove = 30f;
    private const float SicklyFactor = 1.5f;
    private const float SaltBonus = 10f;
    private const float ChapelBonus = 10f;

    /// <summary>So many people find solace in one chapel.</summary>
    public const int SeatsPerChapel = 60;
    private const float ChildAppetite = 0.5f;

    /// <summary>With warm clothing people cool down only half as fast in winter.</summary>
    private const float ClothesFactor = 0.5f;

    private static float PerTick(float days) => Resident.MaxNeed / (days * GameDate.TicksPerDay);

    /// <returns>The cause of death, or null if the resident is alive.</returns>
    public static DeathCause? Advance(Resident resident, Surroundings place, bool isNearFire, bool hasHome)
    {
        Season season = place.Date.Season;
        resident.Satiety = Clamp(resident.Satiety - PerTick(DaysUntilHungry) * (resident.IsChild ? ChildAppetite : 1f) * (place.IsThirsty ? WeatherBehavior.ThirstFactor : 1f));

        float surroundings = isNearFire ? Resident.MaxNeed : Climate.GetOutdoorWarmth(place.Climate, season);
        bool wearsClothes = season == Season.Winter && resident.ClothesTicks > 0;
        if (wearsClothes) resident.ClothesTicks--;
        float cooling = CoolingPerTick * (wearsClothes ? ClothesFactor : 1f) * (place.IsStorm ? WeatherBehavior.StormCooling : 1f);
        float warming = isNearFire ? FireWarmthPerTick : SunWarmthPerTick;
        resident.Warmth = Clamp(resident.Warmth + Math.Clamp(surroundings - resident.Warmth, -cooling, warming));

        float starving = resident.Satiety <= 0 ? PerTick(DaysToStarve) : 0;
        float freezing = resident.Warmth <= 0 ? PerTick(DaysToFreeze) : 0;
        float damage = (starving + freezing) * (resident.Traits.Contains(Trait.Sickly) ? SicklyFactor : 1f);
        float suffering = DiseaseBehavior.Suffer(resident, place.Date);
        damage += suffering;
        bool isWell = resident.Satiety > WellAbove && resident.Warmth > WellAbove && suffering == 0;
        resident.Health = Clamp(resident.Health - damage + (isWell ? PerTick(DaysToHeal) : 0));

        float mood = 0.4f * resident.Satiety + 0.3f * resident.Warmth + 0.3f * resident.Health - (hasHome ? 0 : HomelessPenalty) + (resident.HasSaltedFood ? SaltBonus : 0) + ChapelBonus * place.Solace;
        resident.Contentment = Clamp(resident.Contentment + Math.Clamp(mood - resident.Contentment, -ContentmentPerTick, ContentmentPerTick));

        if (resident.Health > 0) return null;
        if (suffering > starving + freezing) return DeathCause.Disease;
        return freezing > starving ? DeathCause.Cold : DeathCause.Hunger;
    }

    public static float Clamp(float need) => Math.Clamp(need, 0f, Resident.MaxNeed);
}
