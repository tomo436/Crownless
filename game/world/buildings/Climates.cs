using System.Linq;
using Crownless.Simulation;
using Crownless.Simulation.Time;
using Crownless.Simulation.World;

namespace Crownless;

/// <summary>Where snow lies, for the picture.</summary>
public static class Climates
{
    public static bool IsSnowy(Season season, Biome biome) => biome switch
    {
        Biome.Snow => season != Season.Summer,
        Biome.Desert => false,
        _ => season == Season.Winter,
    };

    /// <summary>Whether snow lies in your own village.</summary>
    public static bool IsSnowy(GameState game) =>
        game.Map.Structures.FirstOrDefault() is { } first && IsSnowy(game.Date.Season, game.Map.GetBiome(first.Position));
}
