using System;
using System.Linq;
using Crownless.Simulation.Time;
using Crownless.Simulation.World;
using Godot;

namespace Crownless;

/// <summary>Colours of the landscape for every season and biome.</summary>
public static class Palettes
{
    public static readonly Color Outline = Color.FromHtml("33222a");

    /// <summary>Base colour and colour of the speckles.</summary>
    public readonly record struct Shades(string Main, string Speck);

    public sealed record Palette(
        Shades DeepWater, Shades ShallowWater, Shades Sand, Shades Grass, Shades ForestFloor, Shades Path, Shades Field, Shades[] Trees)
    {
        public Shades Cliff { get; init; } = new("77787c", "a3a4a6");

        public Shades Get(Terrain terrain) => terrain switch
        {
            Terrain.DeepWater => DeepWater,
            Terrain.ShallowWater => ShallowWater,
            Terrain.Sand => Sand,
            Terrain.Grass => Grass,
            Terrain.ForestFloor => ForestFloor,
            Terrain.Path => Path,
            Terrain.Field => Field,
            Terrain.Cliff => Cliff,
            _ => throw new ArgumentOutOfRangeException(nameof(terrain)),
        };
    }

    public static Palette Get(Season season, Biome biome) => biome switch
    {
        Biome.Mountains => GetMountainPalette(season),
        Biome.Snow => GetSnowPalette(season),
        Biome.Desert => GetDesertPalette(season),
        _ => GetGrasslandPalette(season),
    };

    /// <summary>Scree and dark conifers. In winter there is snow here too.</summary>
    private static Palette GetMountainPalette(Season season)
    {
        Palette palette = GetGrasslandPalette(season);
        Shades[] trees = season == Season.Winter ? [new("4d6b64", "e8f0f4"), new("55736a", "f2f7fa"), new("466058", "e8f0f4")]
            : [new("2c5a3c", "3f7550"), new("356544", "4a8058"), new("284f38", "3a6b4a")];
        return season == Season.Winter ? palette with { Grass = new("d3dade", "b9c2c8"), ForestFloor = new("bfcbd0", "a8b5bc"), Trees = trees }
            : palette with { Sand = new("a9a08c", "96907f"), Grass = new("939484", "808274"), ForestFloor = new("71795c", "616a4e"), Trees = trees };
    }

    /// <summary>It hardly thaws even in summer, only some moss shows.</summary>
    private static Palette GetSnowPalette(Season season)
    {
        Palette palette = GetGrasslandPalette(Season.Winter);
        return palette with
        {
            ShallowWater = new("86bbd6", "b9dcea"),
            Grass = season == Season.Summer ? new("dbe6e6", "b9cbb8") : new("e8f0f5", "d2e0ea"),
            ForestFloor = season == Season.Summer ? new("bccdc6", "a3b8a6") : new("ccdae2", "b7c8d2"),
            Trees = [new("3d6a5c", "e8f0f4"), new("4a7566", "f2f7fa"), new("356053", "dbe8ee")],
        };
    }

    /// <summary>The same all year: light sand and small oases.</summary>
    private static Palette GetDesertPalette(Season season) => GetGrasslandPalette(season == Season.Winter ? Season.Autumn : season) with
    {
        ShallowWater = new("3f93b0", "56a9c0"),
        Sand = new("ecd8a0", "dfc78a"),
        Grass = new("e0bd74", "d2ab60"),
        ForestFloor = new("a8ac58", "929a48"),
        Trees = [new("4d8a45", "74ad55"), new("5a9440", "86b84e"), new("9a7a48", "b8965c")],
    };

    private static Palette GetGrasslandPalette(Season season) => season switch
    {
        Season.Spring => new(new("2b5c94", "31659f"), new("4289bd", "569bca"), new("dcc488", "cfb576"),
            new("7ab33f", "8cc450"), new("5b9136", "6da242"), new("b48f5b", "a4804f"), new("8a6038", "74502e"),
            [new("3d8440", "5da84c"), new("4b8f3a", "74b550"), new("b8708f", "e0a0b8")]),
        Season.Summer => new(new("2b5c94", "31659f"), new("3f83b8", "5296c6"), new("dcc488", "cfb576"),
            new("689f38", "5f9433"), new("4f8130", "466f2b"), new("bb955f", "ab8653"), new("8f643b", "795330"),
            [new("2f6b34", "43873f"), new("356f2f", "4c8c3c"), new("28603a", "3a7a45")]),
        Season.Autumn => new(new("2b5c94", "31659f"), new("3c7aab", "4e8bb8"), new("d3b97e", "c4a96d"),
            new("9a9a3e", "ad8c3a"), new("80662f", "a8622a"), new("a98553", "996f45"), new("7f5834", "6b492a"),
            [new("b0561f", "d67a2c"), new("b8862a", "dbab3e"), new("28603a", "3a7a45")]),
        Season.Winter => new(new("2b5c94", "31659f"), new("5a93bb", "8bb8d2"), new("dedbd0", "cdc8ba"),
            new("e4ecf1", "d2dee7"), new("cbd8df", "b7c7d0"), new("c4b7a4", "b3a48f"), new("d5d2cc", "b5a896"),
            [new("7d919b", "f2f7fa"), new("8799a1", "f2f7fa"), new("41705a", "f2f7fa")]),
        _ => throw new ArgumentOutOfRangeException(nameof(season)),
    };

    /// <summary>Colour of a tile on the overview map.</summary>
    public static Color GetMapColor(Season season, Biome biome, Terrain terrain, bool hasTree)
    {
        Palette palette = Get(season, biome);
        return Color.FromHtml(hasTree ? palette.Trees[0].Main : palette.Get(terrain).Main);
    }

    /// <summary>The same picture once per season.</summary>
    public static Texture2D[] ForEachSeason(Func<Season, Image> draw) =>
        Enum.GetValues<Season>().Select(season => (Texture2D)ImageTexture.CreateFromImage(draw(season))).ToArray();
}
