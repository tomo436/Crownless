using System;
using System.Linq;
using Crownless.Simulation.Time;
using Crownless.Simulation.World;
using Godot;

namespace Crownless;

/// <summary>Tiles drawn by code for all seasons and biomes until there is proper terrain art.</summary>
public static class PlaceholderTiles
{
    public const int GroundVariants = 4;
    /// <summary>Different trees per biome.</summary>
    public const int TreeVariants = 3;
    public const int CropStages = 3;

    private static readonly Biome[] Biomes = Enum.GetValues<Biome>();
    private static readonly int TerrainCount = Enum.GetValues<Terrain>().Length;
    private static readonly int TreeColumns = TreeVariants * Biomes.Length;

    private const int Size = WorldView.TileSize;
    private const int TreeHeight = 24;
    private const int FurrowDistance = 4;

    private static readonly Color Outline = Color.FromHtml("33222a");

    /// <summary>Speckled ground and how dense the speckles are.</summary>
    private static readonly (Terrain Terrain, int Specks)[] GroundSpecks =
    [
        (Terrain.DeepWater, 5), (Terrain.ShallowWater, 6), (Terrain.Sand, 8), (Terrain.Grass, 9), (Terrain.ForestFloor, 12), (Terrain.Path, 9),
    ];

    /// <summary>Base colour and colour of the speckles.</summary>
    private readonly record struct Shades(string Main, string Speck);

    private sealed record Palette(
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

    public static Texture2D[] CreateGroundTextures() => ForEachSeason(DrawGround);

    public static Texture2D[] CreateTreeTextures() => ForEachSeason(DrawTrees);

    public static TileSet CreateGroundTileSet(Texture2D texture) => CreateTileSet(texture, GroundVariants, TerrainCount * Biomes.Length, Size);

    /// <summary>Tile in the ground image: the biomes are stacked, each with one row per terrain type.</summary>
    public static Vector2I PickGround(Terrain terrain, Biome biome, int variant) => new(variant % GroundVariants, GroundRow(terrain, biome));

    public static Vector2I PickTree(Biome biome, int variant) => new((int)biome * TreeVariants + variant % TreeVariants, 0);

    /// <summary>Colour of a tile on the overview map.</summary>
    public static Color GetMapColor(Season season, Biome biome, Terrain terrain, bool hasTree)
    {
        Palette palette = GetPalette(season, biome);
        return Color.FromHtml(hasTree ? palette.Trees[0].Main : palette.Get(terrain).Main);
    }

    private static int GroundRow(Terrain terrain, Biome biome) => (int)biome * TerrainCount + (int)terrain;

    /// <summary>Grain in three stages: seedlings, green and ripe.</summary>
    public static TileSet CreateCropTileSet() => CreateTileSet(ImageTexture.CreateFromImage(DrawCrops()), CropStages, 1, Size);

    public static TileSet CreateTreeTileSet(Texture2D texture)
    {
        TileSet tileSet = CreateTileSet(texture, TreeColumns, 1, TreeHeight);
        var source = (TileSetAtlasSource)tileSet.GetSource(0);
        for (int column = 0; column < TreeColumns; column++)
        {
            TileData data = source.GetTileData(new Vector2I(column, 0), 0);
            data.TextureOrigin = new Vector2I(0, (TreeHeight - Size) / 2);
            data.YSortOrigin = Size / 2;
        }
        return tileSet;
    }

    private static Palette GetPalette(Season season, Biome biome) => biome switch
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

    private static Texture2D[] ForEachSeason(Func<Season, Image> draw) =>
        Enum.GetValues<Season>().Select(season => (Texture2D)ImageTexture.CreateFromImage(draw(season))).ToArray();

    private static TileSet CreateTileSet(Texture2D texture, int columns, int rows, int tileHeight)
    {
        var source = new TileSetAtlasSource
        {
            Texture = texture,
            TextureRegionSize = new Vector2I(Size, tileHeight),
            // Without padding the tiles are arranged exactly as in the textures of the other seasons.
            UseTexturePadding = false,
        };
        for (int row = 0; row < rows; row++)
        {
            for (int column = 0; column < columns; column++) source.CreateTile(new Vector2I(column, row));
        }

        var tileSet = new TileSet { TileSize = new Vector2I(Size, Size) };
        tileSet.AddSource(source, 0);
        return tileSet;
    }

    private static Image DrawGround(Season season)
    {
        Image image = Image.CreateEmpty(GroundVariants * Size, TerrainCount * Biomes.Length * Size, false, Image.Format.Rgba8);
        // The same seed for all seasons, so that the patterns stay in place when they change.
        var random = new Random(1);
        foreach (Biome biome in Biomes)
        {
            Palette palette = GetPalette(season, biome);
            foreach ((Terrain terrain, int specks) in GroundSpecks) DrawGroundRow(image, random, GroundRow(terrain, biome), palette.Get(terrain), specks);
            DrawFurrows(image, GroundRow(Terrain.Field, biome), palette.Field);
            DrawCliffs(image, random, GroundRow(Terrain.Cliff, biome), palette, season);
        }
        return image;
    }

    /// <summary>Every variant is an angular peak. Side by side they form a ridge.</summary>
    private static void DrawCliffs(Image image, Random random, int row, Palette palette, Season season)
    {
        Color dark = Color.FromHtml("57585e"), main = Color.FromHtml(palette.Cliff.Main), light = Color.FromHtml(palette.Cliff.Speck);
        Color snow = Color.FromHtml("eef4f7");
        for (int variant = 0; variant < GroundVariants; variant++)
        {
            int left = variant * Size, top = row * Size;
            image.FillRect(new Rect2I(left, top, Size, Size), dark);
            int peak = 5 + random.Next(6), height = random.Next(3);
            for (int y = height; y < Size; y++)
            {
                int width = (y - height) * 3 / 4 + 1;
                for (int x = Math.Max(0, peak - width); x <= Math.Min(Size - 1, peak + width); x++)
                {
                    bool isCap = y - height < (season == Season.Winter ? 8 : 3) + (x + variant) % 2;
                    image.SetPixel(left + x, top + y, isCap ? snow : x + y / 5 % 2 < peak ? light : main);
                }
            }
        }
    }

    private static void DrawGroundRow(Image image, Random random, int row, Shades shades, int specks)
    {
        Color main = Color.FromHtml(shades.Main), speck = Color.FromHtml(shades.Speck);
        for (int variant = 0; variant < GroundVariants; variant++)
        {
            image.FillRect(new Rect2I(variant * Size, row * Size, Size, Size), main);
            for (int i = 0; i < specks; i++)
            {
                int x = variant * Size + random.Next(Size - 1), y = row * Size + random.Next(Size);
                image.SetPixel(x, y, speck);
                image.SetPixel(x + 1, y, speck);
            }
        }
    }

    private static void DrawFurrows(Image image, int row, Shades shades)
    {
        image.FillRect(new Rect2I(0, row * Size, GroundVariants * Size, Size), Color.FromHtml(shades.Main));
        for (int y = 1; y < Size; y += FurrowDistance)
        {
            image.FillRect(new Rect2I(0, row * Size + y, GroundVariants * Size, 1), Color.FromHtml(shades.Speck));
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

    private static Image DrawTrees(Season season)
    {
        Image image = Image.CreateEmpty(TreeColumns * Size, TreeHeight, false, Image.Format.Rgba8);
        var random = new Random(2);
        foreach (Biome biome in Biomes)
        {
            Shades[] shades = GetPalette(season, biome).Trees;
            int first = (int)biome * TreeVariants;
            switch (biome)
            {
                case Biome.Grassland:
                    DrawTree(image, random, first, 6.5f, shades[0]);
                    DrawTree(image, random, first + 1, 5.5f, shades[1]);
                    DrawTree(image, random, first + 2, 6.0f, shades[2]);
                    break;
                case Biome.Desert:
                    DrawPalm(image, first, shades[0]);
                    DrawCactus(image, first + 1, shades[1]);
                    DrawDeadTree(image, first + 2, shades[2]);
                    break;
                default:
                    for (int i = 0; i < TreeVariants; i++) DrawConifer(image, random, first + i, top: 2 + i, shades[i]);
                    break;
            }
        }
        return image;
    }

    /// <summary>Draws character by character: # outline, d dark, l light, b trunk.</summary>
    private static void DrawPicture(Image image, int variant, Shades shades, string[] rows)
    {
        for (int y = 0; y < rows.Length; y++)
        {
            for (int x = 0; x < rows[y].Length; x++)
            {
                Color? color = rows[y][x] switch
                {
                    '#' => Outline,
                    'd' => Color.FromHtml(shades.Main),
                    'l' => Color.FromHtml(shades.Speck),
                    'b' => Color.FromHtml("8a5f38"),
                    _ => null,
                };
                if (color is { } c) image.SetPixel(variant * Size + x, TreeHeight - rows.Length + y, c);
            }
        }
    }

    private static void DrawPalm(Image image, int variant, Shades shades) => DrawPicture(image, variant, shades,
    [
        "   ###   ###    ",
        "  #lll# #lll#   ",
        " #ldddl#lddll#  ",
        "#ld###ddd###dl# ",
        "#d#  #ddd#  #d# ",
        " #  #ld#dl#  #  ",
        "   #ld#b#dl#    ",
        "   #d# #b#d#    ",
        "    #  #b##     ",
        "       #b#      ",
        "       #bb#     ",
        "        #b#     ",
        "        #b#     ",
        "        #b#     ",
        "       #bb#     ",
        "       #bb#     ",
        "       ####     ",
    ]);

    private static void DrawCactus(Image image, int variant, Shades shades) => DrawPicture(image, variant, shades,
    [
        "      ###       ",
        "     #lld#      ",
        "     #ldd# ##   ",
        "  ## #lld##ld#  ",
        " #ld##ldd##ld#  ",
        " #ld##lld##ld#  ",
        " #ld##lddddd#   ",
        " #lddddd####    ",
        "  ####lld#      ",
        "     #ldd#      ",
        "     #lld#      ",
        "     #ldd#      ",
        "     #lld#      ",
        "     #####      ",
    ]);

    private static void DrawDeadTree(Image image, int variant, Shades shades) => DrawPicture(image, variant, shades,
    [
        "  #       #     ",
        " #l#  #  #d#    ",
        "  #l##l##d#     ",
        "   #ll#dd# #    ",
        "    #lldd##d#   ",
        " ##  #ld#dd#    ",
        "#ll###lddd#     ",
        " ##lllld##      ",
        "   ###ld#       ",
        "     #ld#       ",
        "     #ld#       ",
        "    #lldd#      ",
        "    ######      ",
    ]);

    /// <summary>Three rings of branches that get wider towards the bottom.</summary>
    private static void DrawConifer(Image image, Random random, int variant, int top, Shades shades)
    {
        Color dark = Color.FromHtml(shades.Main), light = Color.FromHtml(shades.Speck);
        int left = variant * Size;
        image.FillRect(new Rect2I(left + 6, 19, 4, 5), Outline);
        image.FillRect(new Rect2I(left + 7, 19, 2, 4), Color.FromHtml("6b452b"));
        for (int y = top; y < 20; y++)
        {
            int step = y - top, reach = Math.Min(1 + step / 6 + step % 6 * 3 / 4 + step / 6, 7);
            for (int x = 8 - reach; x < 8 + reach; x++)
            {
                bool isEdge = x == 8 - reach || x == 7 + reach || y == top || y == 19;
                bool isLit = x < 8 && step % 6 < 4 && random.NextDouble() < 0.8;
                image.SetPixel(left + x, y, isEdge ? Outline : isLit ? light : dark);
            }
        }
    }

    private static void DrawTree(Image image, Random random, int variant, float radius, Shades shades)
    {
        Color dark = Color.FromHtml(shades.Main), light = Color.FromHtml(shades.Speck);
        int left = variant * Size;
        image.FillRect(new Rect2I(left + 6, 15, 4, 9), Outline);
        image.FillRect(new Rect2I(left + 7, 15, 2, 8), Color.FromHtml("7a4f30"));

        for (int y = 0; y < TreeHeight; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                float dx = x - 7.5f, dy = (y - 9f) * 0.85f;
                float distance = MathF.Sqrt(dx * dx + dy * dy);
                if (distance > radius + 1f) continue;

                bool isLit = dx + dy < -1f && random.NextDouble() < 0.75;
                image.SetPixel(left + x, y, distance > radius ? Outline : isLit ? light : dark);
            }
        }
    }
}
