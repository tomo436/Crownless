using System;
using System.Collections.Generic;
using Crownless.Simulation.Time;
using Crownless.Simulation.World;
using Godot;

namespace Crownless;

/// <summary>Small things on the ground that are only for show. The first ones sway in the wind.</summary>
public enum Plant
{
    Tuft,
    TallGrass,
    Flowers,
    Blossoms,
    Bush,
    Fern,
    Reeds,
    Mushrooms,
    Pebbles,
    Boulder,
    Stump,
    Log,
    Lily,
    /// <summary>Bones in the desert, ice in the snow, otherwise a mossy stone.</summary>
    Rarity,
}

/// <summary>Pictures of plants, stones and dead wood, one row per biome.</summary>
public static class PlantTiles
{
    /// <summary>How many kinds sway, from the start of the list.</summary>
    public const int Swaying = (int)Plant.Mushrooms;
    private const int Size = WorldView.TileSize;

    private static readonly Plant[] Kinds = Enum.GetValues<Plant>();
    private static readonly Biome[] Biomes = Enum.GetValues<Biome>();

    public static Texture2D[] CreateTextures() => Palettes.ForEachSeason(Draw);

    public static Vector2I Find(Plant plant, Biome biome) => new((int)plant, (int)biome);

    public static TileSet CreateTileSet(Texture2D texture)
    {
        var source = new TileSetAtlasSource { Texture = texture, TextureRegionSize = new Vector2I(Size, Size), UseTexturePadding = false };
        foreach (Biome biome in Biomes)
        {
            foreach (Plant plant in Kinds) source.CreateTile(Find(plant, biome));
        }
        var tileSet = new TileSet { TileSize = new Vector2I(Size, Size) };
        tileSet.AddSource(source, 0);
        return tileSet;
    }

    /// <summary>What grows on a tile, or null for most of them. The same number always gives the same answer.</summary>
    /// <param name="number">Random number from 0 to 9999 that belongs to the tile.</param>
    public static Plant? Pick(Terrain terrain, Biome biome, bool isByWater, int number)
    {
        int kind = number / 100, share = number % 100;
        switch (terrain)
        {
            case Terrain.ShallowWater when biome is not Biome.Snow:
                return isByWater && share < 16 ? kind < 60 ? Plant.Reeds : Plant.Lily : null;
            case Terrain.Sand when isByWater && biome is not Biome.Snow:
                return share < 14 ? kind < 70 ? Plant.Reeds : Plant.Pebbles : null;
            case Terrain.Sand:
                return share < 5 ? kind < 45 ? Plant.Pebbles : kind < 85 ? Plant.Tuft : Plant.Rarity : null;
            case Terrain.Grass when biome == Biome.Grassland:
                return share < 17 ? kind < 32 ? Plant.Tuft : kind < 50 ? Plant.TallGrass : kind < 68 ? Plant.Flowers : kind < 84 ? Plant.Blossoms : kind < 91 ? Plant.Bush : kind < 98 ? Plant.Pebbles : Plant.Boulder : null;
            case Terrain.Grass:
                return share < 9 ? kind < 40 ? Plant.Tuft : kind < 50 ? Plant.Flowers : kind < 80 ? Plant.Pebbles : kind < 93 ? Plant.Boulder : Plant.Rarity : null;
            case Terrain.ForestFloor:
                return share < 30 ? kind < 38 ? Plant.Fern : kind < 55 ? Plant.Bush : kind < 70 ? Plant.Mushrooms : kind < 80 ? Plant.Tuft : kind < 88 ? Plant.Stump : kind < 95 ? Plant.Log : Plant.Rarity : null;
            default:
                return null;
        }
    }

    private static Image Draw(Season season)
    {
        Image image = Image.CreateEmpty(Kinds.Length * Size, Biomes.Length * Size, false, Image.Format.Rgba8);
        foreach (Biome biome in Biomes)
        {
            Dictionary<char, Color> colors = GetColors(season, biome);
            foreach (Plant plant in Kinds)
            {
                string[] rows = GetPicture(plant, biome);
                int left = (int)plant * Size, top = ((int)biome + 1) * Size - rows.Length;
                for (int y = 0; y < rows.Length; y++)
                {
                    for (int x = 0; x < rows[y].Length; x++)
                    {
                        if (colors.TryGetValue(rows[y][x], out Color color)) image.SetPixel(left + x, top + y, color);
                    }
                }
            }
        }
        return image;
    }

    /// <summary>
    /// g G grass, p P q leaves from dark to light, f F flowers, c heart of a flower, r red, s S stone, b B wood, m moss, w white, o outline, . shadow.
    /// Letters that are missing are not drawn, for example flowers in winter.
    /// </summary>
    private static Dictionary<char, Color> GetColors(Season season, Biome biome)
    {
        Palettes.Palette palette = Palettes.Get(season, biome);
        bool isWhite = biome == Biome.Snow || season == Season.Winter && biome != Biome.Desert;
        Color grass = Color.FromHtml(palette.Grass.Main), leaf = Color.FromHtml(palette.Trees[1].Main);
        var colors = new Dictionary<char, Color>
        {
            ['g'] = isWhite ? Color.FromHtml("a39b78") : biome == Biome.Desert ? Color.FromHtml("a98b45") : grass.Darkened(0.28f),
            ['G'] = isWhite ? Color.FromHtml("c9c19c") : biome == Biome.Desert ? Color.FromHtml("c9a95a") : grass.Lightened(0.25f),
            ['p'] = leaf.Darkened(0.25f),
            ['P'] = leaf,
            ['q'] = isWhite ? Color.FromHtml("f2f7fa") : Color.FromHtml(palette.Trees[1].Speck),
            ['s'] = Color.FromHtml("85848b"),
            ['S'] = isWhite ? Color.FromHtml("eef4f7") : Color.FromHtml("b1afb3"),
            ['b'] = Color.FromHtml("6b452b"),
            ['B'] = Color.FromHtml("a87a4d"),
            ['m'] = isWhite ? Color.FromHtml("eef4f7") : Color.FromHtml("6f9440"),
            ['w'] = Color.FromHtml("f4efe2"),
            ['o'] = Palettes.Outline,
            ['.'] = new Color(0.08f, 0.07f, 0.12f, 0.25f),
        };
        if (!isWhite) colors['r'] = Color.FromHtml("c8402f");
        if (season == Season.Winter || biome == Biome.Snow && season != Season.Summer) return colors;
        (string first, string second) = season switch
        {
            Season.Spring => ("f2c53d", "e88fb4"),
            Season.Summer => ("d9483b", "7d8fe0"),
            _ => ("c77f35", "a06bb0"),
        };
        colors['f'] = Color.FromHtml(first);
        colors['F'] = Color.FromHtml(second);
        colors['c'] = Color.FromHtml("fff3b8");
        return colors;
    }

    private static string[] GetPicture(Plant plant, Biome biome) => plant switch
    {
        Plant.Tuft =>
        [
            "     G          ",
            "  g  G g        ",
            "  g gG g        ",
            "   ggggG        ",
            "                ",
            "                ",
        ],
        Plant.TallGrass =>
        [
            "       G        ",
            "   G   G  G     ",
            "   G g G  G     ",
            " G g g g gG     ",
            " G g gGg g  G   ",
            "  gg gGgg  gG   ",
            "   gggggg gg    ",
            "    gggg        ",
            "                ",
        ],
        Plant.Flowers =>
        [
            "   f            ",
            "  fcf     f     ",
            "   f     fcf    ",
            "   g  f   f     ",
            "  Gg fcf  g     ",
            "   g  f  Gg     ",
            "      g   g     ",
            "     Gg         ",
            "      g         ",
            "                ",
        ],
        Plant.Blossoms =>
        [
            "        FF      ",
            "  FF    FF      ",
            "  FF     g  F   ",
            "   g FF  g FFF  ",
            "   g FF  g  g   ",
            "  Gg  g Gg  g   ",
            "   g Gg  g Gg   ",
            "      g         ",
            "                ",
        ],
        Plant.Bush when biome == Biome.Desert =>
        [
            "   g  G   g     ",
            "    g G  g      ",
            " g   gGgg  g    ",
            "  gg gGg gg     ",
            "    ggGgg       ",
            "   ..ggg...     ",
            "                ",
        ],
        Plant.Bush =>
        [
            "     oooo       ",
            "   ooqqqPoo     ",
            "  oqqPqPPPPo    ",
            " oqPPrPPPPppo   ",
            " oPPPPPPrPppo   ",
            " oPrPPpPPpppo.  ",
            "  oppPppppoo..  ",
            "   oooooooo..   ",
            "    .......     ",
            "                ",
        ],
        Plant.Fern =>
        [
            "      q         ",
            "  q   P   q     ",
            "   P  Pq P      ",
            " q  P P P  q    ",
            "  PP pPp PP     ",
            "    ppppp       ",
            "   PP p PP      ",
            "  q   p   q     ",
            "                ",
        ],
        Plant.Reeds =>
        [
            "    b     b     ",
            "    b  G  b     ",
            "    b  G  b  G  ",
            "  G g  g  g  G  ",
            "  G g  g bg  g  ",
            "  g g  g bg  g  ",
            "  g gG g gg Gg  ",
            "   ggg g gg g   ",
            "   gg  ggg gg   ",
            "                ",
        ],
        Plant.Mushrooms =>
        [
            "    rrr         ",
            "   rwrrr        ",
            "   rrrwr   rr   ",
            "     w    rrwr  ",
            "     w     w    ",
            "    www    w.   ",
            "    ....        ",
            "                ",
        ],
        Plant.Pebbles =>
        [
            "         SS     ",
            "  SS    SSss    ",
            " SSss    ss.    ",
            "  ss.           ",
            "       S        ",
            "      Ss.       ",
            "                ",
        ],
        Plant.Boulder =>
        [
            "     oooo       ",
            "   ooSSSSoo     ",
            "  oSSSSSSsso    ",
            "  oSSSsSSssso   ",
            " oSSSssSssssso  ",
            " oSmsssssssmso. ",
            " ommmsssssmmmo..",
            "  oooooooooo... ",
            "    ........    ",
            "                ",
        ],
        Plant.Stump =>
        [
            "    oooooo      ",
            "   oBBBBBBo     ",
            "  oBBbbbbBBo    ",
            "  oBBBBBBBBo    ",
            "  oboooooobo    ",
            "  obbBbbBbbo.   ",
            " obbbBbbBbbbo.  ",
            "  ooooooooo..   ",
            "                ",
        ],
        Plant.Log =>
        [
            "   oooooooooo   ",
            "  oBomBmmbBbbo  ",
            " oBbBobbbbBbbo  ",
            " oBBBobBbbbbbo. ",
            "  ooooooooooo.. ",
            "   ...........  ",
            "                ",
        ],
        Plant.Lily =>
        [
            "   PPP          ",
            "  PPqPP    PP   ",
            "  PP PP   PqP   ",
            "   PPP f   PP   ",
            "      fcf       ",
            "    PP f        ",
            "    PPPPP       ",
            "     PPP        ",
            "                ",
            "                ",
        ],
        _ when biome == Biome.Desert =>
        [
            "   ww           ",
            "  wowow  w w w  ",
            "  wwwww  w w w  ",
            "   w w  wwwwwww ",
            "         w w w  ",
            "   ...........  ",
            "                ",
        ],
        _ when biome == Biome.Snow =>
        [
            "      w         ",
            "     wSw   w    ",
            "  w  wSs  wS    ",
            " wS  wSs  wSs   ",
            " wSs wSss wSs   ",
            " wSswwSssswSs.  ",
            "  ...........   ",
            "                ",
        ],
        _ =>
        [
            "    ooooo       ",
            "   ommmmSoo     ",
            "  ommSmmmsso    ",
            " omSSsmSsssmo   ",
            " oSSssssssmmo.  ",
            "  ooooooooo..   ",
            "    .......     ",
            "                ",
        ],
    };
}
