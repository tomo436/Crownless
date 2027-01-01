using System;
using Crownless.Simulation.Time;
using Crownless.Simulation.World;
using Godot;

namespace Crownless;

/// <summary>Trees drawn by code. They are larger than a tile and not always exactly in its middle, so that forests look grown and not planted.</summary>
public static class TreeTiles
{
    /// <summary>Different trees per biome.</summary>
    public const int Variants = 6;
    public const int Width = 32, Height = 40;

    private const int Size = WorldView.TileSize;
    private const int Foot = Height - 3;
    private const string Bark = "7a4f30", DarkBark = "5c3a26";

    private static readonly Biome[] Biomes = Enum.GetValues<Biome>();
    private static readonly int Columns = Variants * Biomes.Length;

    /// <summary>How far the foot of every variant stands from the middle of the tile.</summary>
    private static readonly int[] Shifts = [0, -3, 3, -1, 4, -4];

    public static Texture2D[] CreateTextures() => Palettes.ForEachSeason(Draw);

    public static Vector2I Pick(Biome biome, int variant) => new((int)biome * Variants + variant % Variants, 0);

    public static TileSet CreateTileSet(Texture2D texture)
    {
        // Without padding the tiles are arranged exactly as in the textures of the other seasons.
        var source = new TileSetAtlasSource { Texture = texture, TextureRegionSize = new Vector2I(Width, Height), UseTexturePadding = false };
        var tileSet = new TileSet { TileSize = new Vector2I(Size, Size) };
        tileSet.AddSource(source, 0);
        for (int column = 0; column < Columns; column++)
        {
            source.CreateTile(new Vector2I(column, 0));
            TileData data = source.GetTileData(new Vector2I(column, 0), 0);
            data.TextureOrigin = new Vector2I(0, (Height - Size) / 2);
            data.YSortOrigin = Size / 2;
        }
        return tileSet;
    }

    private static Image Draw(Season season)
    {
        Image image = Image.CreateEmpty(Columns * Width, Height, false, Image.Format.Rgba8);
        // The same seed for all seasons, so that a tree keeps its shape.
        var random = new Random(2);
        foreach (Biome biome in Biomes)
        {
            Palettes.Shades[] shades = Palettes.Get(season, biome).Trees;
            for (int variant = 0; variant < Variants; variant++)
            {
                var tree = new Canvas(image, ((int)biome * Variants + variant) * Width, 16 + Shifts[variant], new Tones(shades[variant % shades.Length]), random);
                if (biome == Biome.Desert) DrawDesert(tree, variant);
                else if (biome == Biome.Grassland) DrawBroadleaf(tree, variant);
                else DrawConifer(tree, variant);
            }
        }
        return image;
    }

    private sealed class Tones(Palettes.Shades shades)
    {
        public Color Dark { get; } = Color.FromHtml(shades.Main).Darkened(0.22f);
        public Color Main { get; } = Color.FromHtml(shades.Main);
        public Color Light { get; } = Color.FromHtml(shades.Speck);
        public Color Bright { get; } = Color.FromHtml(shades.Speck).Lightened(0.22f);
    }

    /// <param name="Middle">Column of the trunk within the picture of this tree.</param>
    private sealed record Canvas(Image Image, int Left, int Middle, Tones Tones, Random Random)
    {
        public void Dot(int x, int y, Color color)
        {
            if (x is >= 0 and < Width && y is >= 0 and < Height) Image.SetPixel(Left + x, y, color);
        }

        public void Box(int x, int y, int width, int height, Color color)
        {
            for (int row = y; row < y + height; row++)
            {
                for (int column = x; column < x + width; column++) Dot(column, row, color);
            }
        }

        /// <summary>Flat shadow on the ground, a little to the right because the light comes from the left.</summary>
        public void Shadow(int radius)
        {
            for (int y = -3; y <= 2; y++)
            {
                int half = (int)(radius * MathF.Sqrt(1 - y * y / 10f));
                for (int x = -half; x <= half; x++) Dot(Middle + 2 + x, Foot + y, new Color(0.08f, 0.07f, 0.12f, 0.28f));
            }
        }

        public void Trunk(int top, int width, string bark, string dark)
        {
            int left = Middle - width / 2;
            Box(left - 1, top, width + 2, Foot - top + 1, Palettes.Outline);
            Box(left, top, width, Foot - top, Color.FromHtml(bark));
            Box(left + width - 1, top, 1, Foot - top, Color.FromHtml(dark));
            // Roots
            Dot(left - 2, Foot, Palettes.Outline);
            Dot(left + width + 1, Foot, Palettes.Outline);
        }

        /// <summary>A crown made of round clumps of leaves that are lit from the top left.</summary>
        public void Crown(params (float X, float Y, float Radius)[] clumps)
        {
            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++)
                {
                    float light = float.NegativeInfinity;
                    bool isEdge = false;
                    foreach ((float clumpX, float clumpY, float radius) in clumps)
                    {
                        float dx = x - Middle - clumpX, dy = (y - clumpY) * 1.08f;
                        float distance = MathF.Sqrt(dx * dx + dy * dy);
                        if (distance > radius + 1f) continue;
                        isEdge = true;
                        if (distance <= radius) light = Math.Max(light, (-dx * 0.7f - dy) / radius);
                    }
                    if (!isEdge) continue;
                    if (float.IsNegativeInfinity(light))
                    {
                        Dot(x, y, Palettes.Outline);
                        continue;
                    }
                    light += (Random.NextSingle() - 0.5f) * 0.45f;
                    Dot(x, y, light > 0.72f ? Tones.Bright : light > 0.2f ? Tones.Light : light > -0.5f ? Tones.Main : Tones.Dark);
                }
            }
        }
    }

    private static void DrawBroadleaf(Canvas c, int variant)
    {
        switch (variant)
        {
            case 0: // Oak
                c.Shadow(10);
                c.Trunk(24, 4, Bark, DarkBark);
                c.Crown((-5, 16, 6.5f), (5, 17, 6.5f), (0, 11, 7.5f), (0, 19, 6));
                break;
            case 1: // Tall and round
                c.Shadow(8);
                c.Trunk(26, 3, Bark, DarkBark);
                c.Crown((0, 10, 6.5f), (-3, 17, 6.5f), (3, 18, 6.5f));
                break;
            case 2: // Wide, often in blossom
                c.Shadow(9);
                c.Trunk(25, 3, DarkBark, DarkBark);
                c.Crown((-6, 20, 5), (6, 19, 5), (-2, 15, 6.5f), (4, 14, 5.5f));
                break;
            case 3: // Birch
                c.Shadow(7);
                c.Trunk(22, 2, "e8e2d4", "b9b2a5");
                foreach (int y in new[] { 25, 29, 33 }) c.Dot(c.Middle - 1, y, Palettes.Outline);
                c.Crown((0, 7, 4.5f), (-2, 13, 5.5f), (2, 18, 5.5f));
                break;
            case 4: // Young tree
                c.Shadow(6);
                c.Trunk(29, 2, Bark, DarkBark);
                c.Crown((-2, 23, 4.5f), (2, 22, 5));
                break;
            default: // Two trunks
                c.Shadow(9);
                c.Trunk(24, 2, Bark, DarkBark);
                c.Box(c.Middle + 3, 24, 1, 9, Palettes.Outline);
                c.Crown((-4, 13, 6), (5, 17, 6), (0, 20, 5.5f));
                break;
        }
    }

    /// <summary>Rings of branches that get wider towards the bottom.</summary>
    private static void DrawConifer(Canvas c, int variant)
    {
        int top = new[] { 2, 7, 4, 12, 0, 9 }[variant], bottom = 33, rings = variant % 3 == 1 ? 3 : 4;
        int reach = new[] { 9, 8, 10, 6, 8, 9 }[variant];
        c.Shadow(reach - 1);
        c.Trunk(bottom - 1, 3, "6b452b", "4d3222");
        for (int y = top; y <= bottom; y++)
        {
            float part = (y - top) / (float)(bottom - top + 1);
            float inRing = part * rings % 1;
            int ring = (int)(part * rings);
            int half = Math.Max(0, (int)MathF.Round(reach * (ring * 0.72f + 0.35f + inRing * 1.1f) / (rings * 0.72f + 0.7f)));
            bool isRingEnd = (int)((y + 1 - top) / (float)(bottom - top + 1) * rings) != ring;
            for (int x = -half; x <= half; x++)
            {
                bool isEdge = Math.Abs(x) == half || y == top || y == bottom;
                float light = -x / (half + 1f) * 0.7f + 0.55f - inRing * 1.1f + (c.Random.NextSingle() - 0.5f) * 0.4f;
                Color color = isEdge ? Palettes.Outline : isRingEnd ? c.Tones.Dark : light > 0.75f ? c.Tones.Bright : light > 0.3f ? c.Tones.Light : light > -0.4f ? c.Tones.Main : c.Tones.Dark;
                c.Dot(c.Middle + x, y, color);
            }
        }
    }

    private static void DrawDesert(Canvas c, int variant)
    {
        c.Shadow(variant is 0 or 3 ? 7 : 5);
        DrawPicture(c, variant switch { 0 or 3 => Palm, 1 or 4 => Cactus, _ => DeadTree });
    }

    /// <summary>Draws character by character: # outline, d dark, l light, b trunk.</summary>
    private static void DrawPicture(Canvas c, string[] rows)
    {
        for (int y = 0; y < rows.Length; y++)
        {
            for (int x = 0; x < rows[y].Length; x++)
            {
                Color? color = rows[y][x] switch
                {
                    '#' => Palettes.Outline,
                    'd' => c.Tones.Main,
                    'l' => c.Tones.Light,
                    'b' => Color.FromHtml("8a5f38"),
                    _ => null,
                };
                if (color is { } tone) c.Dot(c.Middle - 8 + x, Foot + 1 - rows.Length + y, tone);
            }
        }
    }

    private static readonly string[] Palm =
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
    ];

    private static readonly string[] Cactus =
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
    ];

    private static readonly string[] DeadTree =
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
    ];
}
