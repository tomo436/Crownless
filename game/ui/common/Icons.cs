using System;
using System.Collections.Generic;
using Godot;
using Resource = Crownless.Simulation.Economy.Resource;

namespace Crownless;

/// <summary>Symbols of the displays besides those of the resources.</summary>
public enum Symbol
{
    People,
    Star,
    Meal,
    Flame,
    Build,
    House,
    Shield,
    Crown,
    Scroll,
    Goal,
    Map,
    Menu,
    Bell,
    Heart,
}

/// <summary>Small pictures for displays, drawn by the game itself.</summary>
public static class Icons
{
    private static readonly Dictionary<char, Color> Tones = new()
    {
        ['o'] = Color.FromHtml("1c1210"), ['w'] = Color.FromHtml("f4efe2"), ['s'] = Color.FromHtml("c3c7cf"), ['S'] = Color.FromHtml("868c99"),
        ['b'] = Color.FromHtml("a87343"), ['B'] = Color.FromHtml("704729"), ['y'] = Color.FromHtml("f2c53d"), ['Y'] = Color.FromHtml("c08a30"),
        ['r'] = Color.FromHtml("d2483a"), ['R'] = Color.FromHtml("8f2a22"), ['g'] = Color.FromHtml("74b550"), ['G'] = Color.FromHtml("4b8038"),
        ['k'] = Color.FromHtml("3a3741"), ['K'] = Color.FromHtml("65616f"), ['c'] = Color.FromHtml("efe0b8"), ['C'] = Color.FromHtml("cfae74"),
        ['u'] = Color.FromHtml("4a86e8"), ['U'] = Color.FromHtml("2f5cad"), ['p'] = Color.FromHtml("e8a58c"),
    };

    private static readonly Dictionary<Enum, Texture2D> Known = [];

    public static Texture2D Get(Resource resource) => Get(resource, () => Draw(resource));

    public static Texture2D Get(Symbol symbol) => Get(symbol, () => Draw(symbol));

    public static TextureRect Add(Container parent, Texture2D? texture)
    {
        var icon = new TextureRect { Texture = texture, StretchMode = TextureRect.StretchModeEnum.KeepCentered, MouseFilter = Control.MouseFilterEnum.Pass };
        parent.AddChild(icon);
        return icon;
    }

    private static Texture2D Get(Enum key, Func<string[]> draw)
    {
        if (Known.TryGetValue(key, out Texture2D? known)) return known;
        string[] rows = draw();
        Image image = Image.CreateEmpty(12, 12, false, Image.Format.Rgba8);
        for (int y = 0; y < rows.Length; y++)
        {
            for (int x = 0; x < rows[y].Length; x++)
            {
                if (Tones.TryGetValue(rows[y][x], out Color tone)) image.SetPixel(x, y, tone);
            }
        }
        return Known[key] = Style.ToTexture(image);
    }

    private static string[] Draw(Resource resource) => resource switch
    {
        Resource.Wood => ["............", "....ooooooo.", "...obbbbbboo", "..oBBBBBBoCo", ".oooooooobCo", ".obbbbbboCoo", "obbbbbbbCoo.", "oBBBBBBoCCoo", "ooooooooCCCo", ".oBBBBBoCbCo", "..oooooooCo.", ".........o.."],
        Resource.Coal => ["............", "............", "....oooo....", "...oKKkko...", "..oKkkkkko..", "..okkkokko..", ".ooookoKKoo.", "oKKkkoKkkkko", "okkkkokkkkko", "okkkkkokkkko", ".oooooooooo.", "............"],
        Resource.Stone => ["............", "............", "...ooooo....", "..ossssSoo..", ".osssssSSSo.", ".ossssSSSSo.", "osssSSSSSSSo", "ossSSSSSSKKo", "oSSSSSSKKKKo", ".oSSSKKKKKo.", "..oooooooo..", "............"],
        Resource.Iron => ["............", "............", "............", "....oooooo..", "...owssssSo.", "..owssssSSo.", ".oooooooSSo.", ".osssssoSKo.", "osssssSSoKo.", "oSSSSSSSKoo.", "oooooooooo..", "............"],
        Resource.Gold => ["............", "....oooo....", "..ooyyyyoo..", "..oyywwyyo..", ".oyywyyyYyo.", ".oyywyyyYyo.", ".oyyyyyyYyo.", ".oyyyyyYYyo.", "..oyYYYYyo..", "..ooYYYYoo..", "....oooo....", "............"],
        Resource.Grain => ["....o..o....", "...oyooyo...", "...oyyyyo...", "..ooyyyyoo..", "..oyoyyoyo..", "..oyyooyyo..", "...oyyyyo...", "....oYYo....", "..rrrrrrrr..", "....oYYo....", "...oYYYYo...", "...oooooo..."],
        Resource.Bread => ["............", "............", "...ooooooo..", "..oCCcCCcCo.", ".oCcCCcCCCCo", "oCCCCcCCcCYo", "oCCCCCCCCCYo", "obCCCCCCCYYo", "obbYYYYYYYbo", ".obbbbbbbbo.", "..oooooooo..", "............"],
        Resource.Meat => ["............", "....oooo....", "..oorrrroo..", ".orrppprrro.", ".orpRRpprro.", "orrpRpprrrRo", "orrrpprrrRRo", ".orrrrrrRRo.", "..ooRRRRoo..", ".owwoooo....", ".owo........", "..o........."],
        Resource.Salt => ["............", "....oooo....", "...oCBBCo...", "....oCCo....", "...oCwwCo...", "..oCwwwwCo..", ".oCwwwwwwCo.", ".oCCwwwwCCo.", ".oCCCCCCCYo.", ".oCCCCCCYYo.", "..oooooooo..", "............"],
        Resource.Tools => ["............", "...oooooo...", "..osssssSo..", ".osssSSSSSo.", ".ooooBbooSo.", "....oBbo.oo.", "....oBbo....", "....oBbo....", "....oBbo....", "....oBbo....", "....oooo....", "............"],
        Resource.Swords => ["..........oo", ".........osw", "........oswo", ".......oswo.", "......oswo..", ".oo..oswo...", ".oYooswo....", "..oYYwo.....", "...oYYo.....", "..oBooYo....", ".oBo..oo....", ".oo........."],
        Resource.Bows => ["..ooo.......", ".obbboo.....", "..oobbbo....", "....oobbo...", "....w.obbo..", ".....w.obo..", "......wobbo.", ".......wobo.", "........wbo.", ".........obo", ".........obo", "..........o."],
        Resource.Wool => ["............", "...ooooo....", "..owwwwwoo..", ".owwcwwwwwo.", ".owwwwcwwwo.", "owcwwwwwwcwo", "owwwwcwwwwwo", "owwcwwwwcwco", ".owwwwwcwco.", "..oocccccoo.", "....ooooo...", "............"],
        Resource.Clothes => ["............", ".ooo....ooo.", "ouuuooooUUUo", "ouuuuuuUUUUo", "ouuuyyyyUUUo", "oouuuuuUUUoo", "..ouuuuUUo..", "..ouuuuUUo..", "..ouuuuUUo..", "..oyyyyyyo..", "..oooooooo..", "............"],
        _ => [],
    };

    private static string[] Draw(Symbol symbol) => symbol switch
    {
        Symbol.People => ["............", "...ooo......", "..opppoooo..", "..opppopppo.", "..opppopppo.", "...ooo.ooo..", "..ouuuoorro.", ".ouuuuuorrro", ".ouuuuuorrro", ".oUUUUUoRRRo", ".oooooooooo.", "............"],
        Symbol.Star => [".....oo.....", "....oyyo....", "....oyyo....", ".oooyyyyooo.", "oyyyywwyyyyo", ".oyyyyyyyyo.", "..oyyyyyYo..", "..oyyyyyYo..", ".oyyYooYyYo.", ".oyYo..oYYo.", "..oo....oo..", "............"],
        Symbol.Meal => ["............", "....w..w....", "...w..w.....", "....w..w....", "............", "oooooooooooo", "oCcCgCCrCcCo", "obbbbbbbbbBo", ".obbbbbbbBo.", "..obbbbBBo..", "...oooooo...", "............"],
        Symbol.Flame => [".....oo.....", "....oro.....", "....orro.o..", "..o.orrooro.", ".oroorrrrro.", ".orrrryrrro.", "orrryyyyrrro", "orryywyyyrro", "orryywwyyrro", ".orryyyyrro.", "..oorrrroo..", "....oooo...."],
        Symbol.Build => ["............", "..ooooooo...", ".osssssSSo..", ".osSSSSSSo..", "..ooobooooo.", "....oBo.....", "....obo.....", "....oBo.....", "....obo.....", "....oBo.....", "....ooo.....", "............"],
        Symbol.House => [".....oo.....", "....oYYo....", "...oYyyYo...", "..oYyyyyYo..", ".oYyyyyyyYo.", "oYYYYYYYYYYo", "ooccccccccoo", ".ocBBccuuco.", ".ocBBccuuco.", ".ocBBccccco.", ".oooooooooo.", "............"],
        Symbol.Shield => ["............", ".oooooooooo.", ".orrrsSuuuo.", ".orrrsSuuuo.", ".orrrsSuuuo.", ".ossssSSSSo.", ".ouuusSrrro.", ".ouuusSrrro.", "..ouusSrro..", "...ousSro...", "....osSo....", ".....oo....."],
        Symbol.Crown => ["............", "............", "o....oo....o", "oo..oyyo..oo", "oyooyyyyooyo", "oyyoyyyyoyyo", "oyyyyyyyyyyo", "oyryyuuyyryo", "oYYYYYYYYYYo", "oyyyyyyyyyyo", "oooooooooooo", "............"],
        Symbol.Scroll => ["............", ".ooooooooo..", "oCcccccccCo.", "oCoccccccco.", ".oocKKKKcco.", "..occcccco..", "..ocKKKKco..", "..occcccco..", "..ocKKKcoooo", ".oocccccoCCo", "oCCCCCCCCCo.", "ooooooooooo."],
        Symbol.Goal => ["............", ".oooooooooo.", "ooyyyyyyYYoo", "o.oyywyyYo.o", "o.oyywyyYo.o", ".oooyyyYooo.", "....oyYo....", ".....oo.....", "....oyYo....", "...oyyYYo...", "...oooooo...", "............"],
        Symbol.Map => ["............", ".ooo....ooo.", "occcoooocCCo", "ocgccCCCcCCo", "ogggcCCucCCo", "ocgccCuuuCCo", "occccCCucrCo", "occrcCCCrcro", "occcrCrCcrCo", "occcooooCCCo", ".ooo....ooo.", "............"],
        Symbol.Menu => ["............", "....oooo....", ".oooosSooo..", ".ossssssSSo.", ".ossooooSSo.", "oosso..oSSoo", "ossso..oSSSo", "oosso..oSSoo", ".ossooooSSo.", ".osssssSSSo.", ".oooosSooo..", "....oooo...."],
        Symbol.Bell => [".....oo.....", "....oyyo....", "...oyyyYo...", "..oyywyyYo..", "..oyywyyYo..", "..oyyyyyYo..", "..oyyyyyYo..", ".oyyyyyyYYo.", "oYYYYYYYYYYo", "oooooooooooo", "....oBBo....", ".....oo....."],
        _ => ["............", "..ooo..ooo..", ".owwwoowwwo.", "owwwwwwwwwwo", "owwwwwwwwwwo", "owwwwwwwwwwo", ".owwwwwwwwo.", "..owwwwwwo..", "...owwwwo...", "....owwo....", ".....oo.....", "............"],
    };
}
