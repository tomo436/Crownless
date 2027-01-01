using System;
using System.Collections.Generic;
using Crownless.Simulation.World;
using Godot;

namespace Crownless;

/// <summary>Small things that stand around buildings. They are only for show.</summary>
public enum Prop
{
    Barrel,
    Crate,
    Sacks,
    Firewood,
    Hay,
    FlowerBed,
    Bench,
    Cart,
    Anvil,
    Target,
    Weapons,
    Pumpkins,
    Stones,
    Washing,
    Lantern,
}

/// <summary>Draws the small things and decides which ones belong to which building.</summary>
public static class Props
{
    /// <summary>Where things can stand, seen from the middle of the lower edge of a building.</summary>
    private static readonly Vector2[] Places = [new(-21, 0), new(21, -1), new(-20, -13), new(21, -14)];

    private static readonly Dictionary<Prop, Texture2D> Pictures = [];

    private static readonly Dictionary<char, Color> Colors = new()
    {
        ['o'] = Palettes.Outline,
        ['b'] = Color.FromHtml("6b452b"),
        ['B'] = Color.FromHtml("9a6b42"),
        ['L'] = Color.FromHtml("c4945c"),
        ['s'] = Color.FromHtml("6d6c75"),
        ['S'] = Color.FromHtml("a3a1a6"),
        ['W'] = Color.FromHtml("efe6d0"),
        ['w'] = Color.FromHtml("c9bb9a"),
        ['y'] = Color.FromHtml("cf9d45"),
        ['Y'] = Color.FromHtml("f2cb5c"),
        ['r'] = Color.FromHtml("c8402f"),
        ['g'] = Color.FromHtml("4f7638"),
        ['G'] = Color.FromHtml("7fae4c"),
        ['u'] = Color.FromHtml("56729c"),
        ['k'] = Color.FromHtml("c96a24"),
        ['K'] = Color.FromHtml("ec9a3c"),
        ['.'] = new Color(0.07f, 0.06f, 0.14f, 0.28f),
    };

    /// <summary>The same number always gives the same things.</summary>
    public static IEnumerable<(Prop Prop, Vector2 Place)> Choose(StructureKind kind, int number)
    {
        Prop[] choice = kind switch
        {
            StructureKind.Hut => [Prop.Firewood, Prop.FlowerBed, Prop.Barrel, Prop.Bench, Prop.Washing, Prop.Pumpkins],
            StructureKind.LeaderHouse => [Prop.Lantern, Prop.FlowerBed, Prop.Bench],
            StructureKind.Townhouse => [Prop.Lantern, Prop.FlowerBed, Prop.Crate, Prop.Bench, Prop.Barrel],
            StructureKind.Storage => [Prop.Crate, Prop.Sacks, Prop.Barrel, Prop.Cart],
            StructureKind.Farmhouse => [Prop.Hay, Prop.Cart, Prop.Pumpkins, Prop.Sacks],
            StructureKind.HunterLodge => [Prop.Target, Prop.Firewood],
            StructureKind.Workshop => [Prop.Crate, Prop.Cart, Prop.Stones],
            StructureKind.Bakery => [Prop.Sacks, Prop.Firewood, Prop.Barrel],
            StructureKind.Woodcutter => [Prop.Firewood, Prop.Cart, Prop.Firewood],
            StructureKind.Quarry or StructureKind.Mine => [Prop.Stones, Prop.Cart, Prop.Lantern],
            StructureKind.Smithy => [Prop.Anvil, Prop.Weapons, Prop.Barrel],
            StructureKind.Barracks => [Prop.Target, Prop.Weapons, Prop.Lantern],
            StructureKind.TradingPost => [Prop.Crate, Prop.Cart, Prop.Sacks, Prop.Barrel],
            StructureKind.Healer => [Prop.FlowerBed, Prop.Bench, Prop.Lantern],
            StructureKind.Weaver => [Prop.Washing, Prop.Crate],
            StructureKind.Chapel => [Prop.Lantern, Prop.FlowerBed, Prop.Bench],
            StructureKind.Watchtower => [Prop.Weapons, Prop.Barrel],
            StructureKind.Pasture => [Prop.Hay, Prop.Barrel],
            _ => [],
        };
        if (choice.Length == 0) yield break;
        var random = new Random(number * 7919 + (int)kind);
        int count = 1 + random.Next(Math.Min(3, choice.Length)), firstProp = random.Next(choice.Length), firstPlace = random.Next(2);
        for (int i = 0; i < count; i++) yield return (choice[(firstProp + i) % choice.Length], Places[(firstPlace + i) % Places.Length]);
    }

    /// <summary>The reference point is at the bottom centre.</summary>
    public static Sprite2D Create(Prop prop)
    {
        if (!Pictures.TryGetValue(prop, out Texture2D? picture)) Pictures[prop] = picture = Draw(GetRows(prop));
        return new Sprite2D { Texture = picture, Centered = false, Offset = new Vector2(-picture.GetWidth() / 2, -picture.GetHeight()) };
    }

    private static ImageTexture Draw(string[] rows)
    {
        Image image = Image.CreateEmpty(rows[0].Length, rows.Length, false, Image.Format.Rgba8);
        for (int y = 0; y < rows.Length; y++)
        {
            for (int x = 0; x < rows[y].Length; x++)
            {
                if (Colors.TryGetValue(rows[y][x], out Color color)) image.SetPixel(x, y, color);
            }
        }
        return ImageTexture.CreateFromImage(image);
    }

    private static string[] GetRows(Prop prop) => prop switch
    {
        Prop.Barrel =>
        [
            "  oooo   ",
            " oLLBBo  ",
            "oLooooBo ",
            "oLBBBBbo ",
            "osssssso ",
            "oLBBBBbo.",
            "oLBBBBbo.",
            "osssssso.",
            " oBBbbo..",
            "  oooo.  ",
        ],
        Prop.Crate =>
        [
            "ooooooooo  ",
            "oLLLLLLLo  ",
            "oLbBBBbBo  ",
            "oLBbBbBBo  ",
            "oLBBbBBBo. ",
            "oLBbBbBBo..",
            "oLbBBBbBo..",
            "oBBBBBBBo..",
            "ooooooooo. ",
        ],
        Prop.Sacks =>
        [
            "    oo       ",
            "   oWwo      ",
            "  oWWwwo     ",
            " oWWWwwwooo  ",
            " oWWWwwoWwwo ",
            "oWWWwwoWWwwwo",
            "oWWwwwoWWwwwo",
            " ooooooooooo ",
        ],
        Prop.Firewood =>
        [
            "   oooo      ",
            "  oLBoBo     ",
            " ooBoLBooo   ",
            "oLBoooooLBo  ",
            "oBBoLBoLBBo  ",
            "ooooBBoooooo ",
            "oLBoooLBoLBo.",
            "oBBoLBBBoBBo.",
            " ooooooooooo ",
        ],
        Prop.Hay =>
        [
            "   ooooo     ",
            "  oYYYYyoo   ",
            " oYYyYYyyyo  ",
            "oYyYYyYyyyyo ",
            "oYYYyYyyYyyo.",
            "oyYyYyyyyyyo.",
            "oyyyyYyyybyo.",
            " ooooooooooo ",
        ],
        Prop.FlowerBed =>
        [
            "  r    K    ",
            " rYr  KYK r ",
            "  r G  K rYr",
            "G g rGg G r ",
            " gGrYrgGgGg ",
            "oooooooooooo",
            "oLBLBLBLBLBo",
            "oooooooooooo",
        ],
        Prop.Bench =>
        [
            "ooooooooooo ",
            "oLLLLLLLLLo ",
            "oBBBBBBBBBo ",
            "ooooooooooo ",
            " obo   obo..",
            " obo   obo. ",
            " ooo   ooo  ",
        ],
        Prop.Cart =>
        [
            "  yYy Yyy       ",
            " yYYyyYYyyy     ",
            "ooooooooooooo   ",
            "oLLLLLLLLLLLooo ",
            "oBBBBBBBBBBBbbbo",
            "ooooooooooooooo ",
            " oLLo   oLLo .  ",
            "oLbbLo oLbbLo.  ",
            "oLbbLo oLbbLo   ",
            " oLLo   oLLo    ",
            "  oo     oo     ",
        ],
        Prop.Anvil =>
        [
            "ooooooooo  ",
            "oSSSSSSSoo ",
            " oosssssso ",
            "   osso oo ",
            "  osssso   ",
            " oooooooo  ",
            " oLBBBBbo. ",
            " oLBBBBbo. ",
            "  oooooo   ",
        ],
        Prop.Target =>
        [
            "   ooooo   ",
            "  oWWWWWo  ",
            " oWrrrrrWo ",
            " oWrWWWrWo ",
            " oWrWrWrWo ",
            " oWrWWWrWo ",
            " oWrrrrrWo ",
            "  oWWWWWo  ",
            "  ooooooo  ",
            " obo   obo ",
            " oo     oo.",
        ],
        Prop.Weapons =>
        [
            "  S   S  o  ",
            "  S   S oBo ",
            "  S o S oBo ",
            " ooo Sooo B ",
            "oLLLLLLLLLLo",
            "ooByoooyoooo",
            " oB  o  Boo ",
            " oLLLLLLLLo ",
            " oooooooooo ",
            " oo      oo.",
        ],
        Prop.Pumpkins =>
        [
            "    g        ",
            "  oogoo  g   ",
            " oKKkKko ooo ",
            "oKKKkKkkoKkko",
            "oKKKkKkkoKkko",
            " okkkkko ooo ",
            "  ooooo....  ",
        ],
        Prop.Stones =>
        [
            "    oooo     ",
            "   oSSsso    ",
            "  oSSSssooo  ",
            " ooooooSSsso ",
            "oSSssooSsssso",
            "oSssssosssso.",
            " ooooooooooo ",
        ],
        Prop.Washing =>
        [
            "oo           oo",
            "oBooooooooooooo",
            "oB WWw uu  rroB",
            "oB WWw uu  rroB",
            "oB WWw uuu rroB",
            "oB Ww  uuu   oB",
            "oB       u   oB",
            "oB           oB",
            "oB.          oB",
            "oo..         oo",
        ],
        _ =>
        [
            "  ooo  ",
            " oYYYo ",
            " oYKYo ",
            " oYYYo ",
            "  ooo  ",
            "  oBo  ",
            "  oBo  ",
            "  oBo  ",
            "  oBo  ",
            "  oBo  ",
            " ooBoo.",
            " ooooo.",
        ],
    };
}
