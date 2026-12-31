using Crownless.Simulation.Time;

namespace Crownless.Simulation.World;

/// <summary>How warm it is in the open and how much the village has to heat, depending on where it stands.</summary>
public static class Climate
{
    /// <summary>Coal the winter fire needs, compared with grassland.</summary>
    public static float GetHeating(Biome biome) => biome switch
    {
        Biome.Snow => 1.4f,
        Biome.Desert => 0f,
        _ => 1f,
    };

    /// <summary>Desert winters are mild enough to do without a fire.</summary>
    public static bool NeedsWinterFire(Biome biome) => GetHeating(biome) > 0;

    /// <summary>Warmth people reach away from the fire, from 0 to 100.</summary>
    internal static float GetOutdoorWarmth(Biome biome, Season season) => (biome, season) switch
    {
        (Biome.Desert, Season.Winter) => 60f,
        (Biome.Desert, Season.Autumn) => 75f,
        (Biome.Snow, Season.Spring) => 55f,
        (Biome.Snow, Season.Summer) => 75f,
        (Biome.Snow, Season.Autumn) => 40f,
        (_, Season.Spring) => 70f,
        (_, Season.Summer) => 90f,
        (_, Season.Autumn) => 50f,
        _ => 0f,
    };
}
