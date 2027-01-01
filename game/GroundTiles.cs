using System;
using Crownless.Simulation.Time;
using Crownless.Simulation.World;
using Godot;

namespace Crownless;

/// <summary>Ground and crops drawn by code. The biomes are stacked in one picture, each with one row per terrain.</summary>
public static class GroundTiles
{
    public const int Variants = 8;
    private const int CropStages = 3;
    private const int Size = WorldView.TileSize;
    private const int FurrowDistance = 4;

    private static readonly Biome[] Biomes = Enum.GetValues<Biome>();
    public static readonly int TerrainCount = Enum.GetValues<Terrain>().Length;

    public static Texture2D[] CreateTextures() => Palettes.ForEachSeason(Draw);

    public static int GetRow(Terrain terrain, Biome biome) => (int)biome * TerrainCount + (int)terrain;

    /// <summary>Grain in three stages: seedlings, green and ripe.</summary>
    public static TileSet CreateCropTileSet()
    {
        var source = new TileSetAtlasSource { Texture = ImageTexture.CreateFromImage(DrawCrops()), TextureRegionSize = new Vector2I(Size, Size) };
        for (int stage = 0; stage < CropStages; stage++) source.CreateTile(new Vector2I(stage, 0));
        var tileSet = new TileSet { TileSize = new Vector2I(Size, Size) };
        tileSet.AddSource(source, 0);
        return tileSet;
    }

    private static Image Draw(Season season)
    {
        Image image = Image.CreateEmpty(Variants * Size, TerrainCount * Biomes.Length * Size, false, Image.Format.Rgba8);
        // The same seed for all seasons, so that the patterns stay in place when they change.
        var random = new Random(1);
        foreach (Biome biome in Biomes)
        {
            Palettes.Palette palette = Palettes.Get(season, biome);
            foreach (Terrain terrain in Enum.GetValues<Terrain>())
            {
                for (int variant = 0; variant < Variants; variant++)
                {
                    var tile = new Tile(image, variant * Size, GetRow(terrain, biome) * Size, palette.Get(terrain));
                    tile.Fill();
                    switch (terrain)
                    {
                        case Terrain.DeepWater or Terrain.ShallowWater: DrawWater(tile, random); break;
                        case Terrain.Sand: DrawSand(tile, random); break;
                        case Terrain.Grass: DrawGrass(tile, random, variant, isBarren: biome is Biome.Mountains or Biome.Desert); break;
                        case Terrain.ForestFloor: DrawForestFloor(tile, random); break;
                        case Terrain.Path: DrawPath(tile, random); break;
                        case Terrain.Field: DrawFurrows(tile, random); break;
                        case Terrain.Cliff: DrawScree(tile, random); break;
                    }
                }
            }
        }
        return image;
    }

    /// <summary>One tile of the picture with its colours. Everything outside of the tile continues on the opposite side.</summary>
    private readonly struct Tile(Image image, int left, int top, Palettes.Shades shades)
    {
        public Color Main { get; } = Color.FromHtml(shades.Main);
        public Color Speck { get; } = Color.FromHtml(shades.Speck);
        public Color Shade => Main.Darkened(0.09f);
        public Color Light => Main.Lightened(0.1f);

        public void Fill() => image.FillRect(new Rect2I(left, top, Size, Size), Main);

        public void Dot(int x, int y, Color color) => image.SetPixel(left + (x + Size) % Size, top + (y + Size) % Size, color);

        public void Line(int x, int y, int width, Color color)
        {
            for (int i = 0; i < width; i++) Dot(x + i, y, color);
        }
    }

    private static void DrawWater(Tile tile, Random random)
    {
        for (int i = 0; i < 4; i++) tile.Line(random.Next(Size), random.Next(Size), 2 + random.Next(3), i % 2 == 0 ? tile.Speck : tile.Shade);
    }

    /// <summary>Small ripples left by the wind.</summary>
    private static void DrawSand(Tile tile, Random random)
    {
        for (int i = 0; i < 3; i++)
        {
            int x = random.Next(Size), y = random.Next(Size), width = 3 + random.Next(4);
            tile.Line(x, y, width, tile.Speck);
            tile.Line(x + 1, y + 1, width - 2, tile.Light);
        }
        for (int i = 0; i < 4; i++) tile.Dot(random.Next(Size), random.Next(Size), tile.Speck);
    }

    /// <summary>Blades in small groups. Some tiles stay almost empty, so that the eye can rest.</summary>
    private static void DrawGrass(Tile tile, Random random, int variant, bool isBarren)
    {
        int tufts = variant < 3 ? 1 : 2 + random.Next(2);
        for (int i = 0; i < tufts; i++)
        {
            int x = random.Next(Size), y = random.Next(Size);
            if (isBarren)
            {
                tile.Line(x, y, 2 + random.Next(2), tile.Speck);
                tile.Line(x, y + 1, 2, tile.Shade);
                continue;
            }
            tile.Dot(x, y, tile.Speck);
            tile.Dot(x, y - 1, tile.Speck);
            tile.Dot(x + 1, y, tile.Shade);
            tile.Dot(x + 2, y, tile.Speck);
            tile.Dot(x + 2, y - 1, tile.Light);
            tile.Dot(x + 2, y - 2, tile.Light);
        }
        for (int i = 0; i < 5; i++) tile.Dot(random.Next(Size), random.Next(Size), i % 2 == 0 ? tile.Speck : tile.Shade);
    }

    /// <summary>Fallen leaves, moss and a few twigs.</summary>
    private static void DrawForestFloor(Tile tile, Random random)
    {
        for (int i = 0; i < 9; i++)
        {
            int x = random.Next(Size), y = random.Next(Size);
            tile.Dot(x, y, tile.Speck);
            tile.Dot(x + 1, y + i % 2, i % 3 == 0 ? tile.Shade : tile.Speck);
        }
        for (int i = 0; i < 4; i++) tile.Line(random.Next(Size), random.Next(Size), 2, tile.Shade);
    }

    /// <summary>Trodden earth with pebbles.</summary>
    private static void DrawPath(Tile tile, Random random)
    {
        for (int i = 0; i < 4; i++) tile.Line(random.Next(Size), random.Next(Size), 2 + random.Next(3), tile.Speck);
        for (int i = 0; i < 2; i++)
        {
            int x = random.Next(Size), y = random.Next(Size);
            tile.Line(x, y, 2, tile.Light);
            tile.Line(x, y + 1, 2, tile.Shade.Darkened(0.1f));
        }
    }

    private static void DrawFurrows(Tile tile, Random random)
    {
        for (int y = 1; y < Size; y += FurrowDistance)
        {
            tile.Line(0, y, Size, tile.Speck);
            tile.Line(0, y + 1, Size, tile.Shade);
            tile.Line(random.Next(Size), y + 3, 2, tile.Light);
        }
    }

    /// <summary>Scree at the foot of the mountains, which are drawn by <see cref="Mountains"/>.</summary>
    private static void DrawScree(Tile tile, Random random)
    {
        for (int i = 0; i < 7; i++)
        {
            int x = random.Next(Size), y = random.Next(Size), width = 2 + random.Next(2);
            tile.Line(x, y, width, tile.Light);
            tile.Line(x, y + 1, width, tile.Speck);
            tile.Line(x, y + 2, width, tile.Shade.Darkened(0.15f));
        }
    }

    private static Image DrawCrops()
    {
        (int Height, string Stem, string Tip)[] stages = [(2, "5da84c", "7cc45f"), (4, "4b8f3a", "74b550"), (6, "b8862a", "f0cf5a")];
        Image image = Image.CreateEmpty(CropStages * Size, Size, false, Image.Format.Rgba8);
        for (int stage = 0; stage < CropStages; stage++)
        {
            (int height, string stem, string tip) = stages[stage];
            // Each row of stalks stands on a furrow.
            for (int bottom = 1 + FurrowDistance; bottom < Size; bottom += FurrowDistance)
            {
                for (int x = 1 + bottom / FurrowDistance % 2; x < Size; x += 3)
                {
                    int left = stage * Size + x, top = Math.Max(bottom - height + 1, 0);
                    image.FillRect(new Rect2I(left, top, 1, bottom - top + 1), Color.FromHtml(stem));
                    image.FillRect(new Rect2I(left, top, 1, (height + 1) / 2), Color.FromHtml(tip));
                }
            }
        }
        return image;
    }
}
