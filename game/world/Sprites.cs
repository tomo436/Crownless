using System;
using System.Collections.Generic;
using System.Linq;
using Crownless.Simulation.Combat;
using Crownless.Simulation.People;
using Crownless.Simulation.Realms;
using Crownless.Simulation.World;
using Godot;

namespace Crownless;

/// <summary>Maps buildings and residents to their images from the sheets in assets/.</summary>
public static class Sprites
{
    private const int CharacterSize = 16;
    private const int StructureSize = 32;
    private const int SheetColumns = 8;

    /// <summary>In these sheets the middle columns are offset from the grid.</summary>
    private static readonly int[] CleanColumns = [1, 2, 7, 8];

    /// <summary>Banners already coloured, so that not every village needs its own copy.</summary>
    private static readonly Dictionary<Color, Texture2D> Banners = [];

    private const float MarcherTint = 0.45f;
    private static readonly Color DefenderColor = new(1f, 0.66f, 0.6f);

    private static readonly int[] BanditColumns = [1, 6, 7];

    /// <summary>Only these wolves are complete and face right.</summary>
    private static readonly (int Row, int Column)[] WolfPictures = [(1, 4), (2, 8), (3, 8), (4, 4), (5, 8)];

    private static readonly int[] MerchantColumns = [1, 7, 8];

    private static readonly int[] EnvoyColumns = [1, 2, 8];

    /// <summary>Only some of these pictures are complete. The chosen ones also differ well.</summary>
    private static readonly (int Row, int Column)[] KingPictures = [(2, 6), (3, 7), (4, 7), (5, 8), (6, 8), (3, 1)];
    private static readonly (int Row, int Column)[] QueenPictures = [(1, 8), (2, 6), (2, 8), (3, 7), (5, 7), (7, 8)];

    /// <summary>Portraits already enlarged, because the panels ask for them all the time.</summary>
    private static readonly Dictionary<(string Sheet, int Row, int Column), Texture2D> Portraits = [];

    private static readonly int[] DonkeyColumns = [1, 7];

    /// <summary>In the last row some donkeys lack a head.</summary>
    private const int DonkeyRows = 7;

    private static readonly (int Row, int Column)[] GrasslandHouses = [(1, 5)];
    private static readonly (int Row, int Column)[] MountainHouses = [(1, 1), (3, 5), (4, 3), (7, 5)];
    private static readonly (int Row, int Column)[] SnowHouses = [(1, 4), (2, 8), (4, 7), (6, 4)];
    private static readonly (int Row, int Column)[] DesertHouses = [(1, 2), (3, 3), (5, 4), (7, 1)];

    /// <summary>Well-kept pictures of the most common buildings, so that no two streets look the same. The first one is the icon.</summary>
    private static readonly Dictionary<StructureKind, (string Sheet, (int Row, int Column)[] Pictures)> Varieties = new()
    {
        [StructureKind.Hut] = ("buildings/huts", [(1, 3), (1, 1), (2, 2), (3, 1), (4, 3), (1, 5), (5, 5), (5, 3), (3, 3), (1, 6), (4, 6), (6, 1), (6, 6), (2, 6)]),
        [StructureKind.Farmhouse] = ("buildings/farmhouses", [(7, 7), (1, 4), (2, 2), (2, 4), (3, 3), (3, 7), (4, 2), (4, 3), (5, 3), (5, 6), (6, 2), (6, 4), (7, 1), (7, 3), (8, 2)]),
        [StructureKind.Storage] = ("buildings/storage", [(1, 1), (1, 2), (1, 5), (3, 4), (4, 2), (6, 1)]),
        [StructureKind.Woodcutter] = ("buildings/woodcutters", [(5, 6), (1, 1), (1, 3), (1, 5), (1, 7), (1, 8)]),
    };

    private static readonly Dictionary<(Texture2D, Rect2), Vector2> Chimneys = [];
    private static readonly Dictionary<Texture2D, Image> Images = [];

    private static readonly (Deposit Kind, string Sheet, int[] Columns)[] DepositSheets =
    [
        (Deposit.Stone, "terrain/rocks", [1, 2]),
        (Deposit.Iron, "terrain/iron_ore", [1, 2, 8]),
        (Deposit.Gold, "terrain/gold_ore", [1, 2]),
    ];

    /// <summary>How someone is dressed. Armed people of a vassal look like soldiers too.</summary>
    public static SoldierKind GetUniform(Resident person) => person.IsTrainedSoldier ? person.Soldier
        : !person.IsLevy ? SoldierKind.None
        : person.Weapon switch { Weapon.Sword => SoldierKind.Swordsman, Weapon.Bow => SoldierKind.Archer, _ => SoldierKind.None };

    /// <summary>The reference point is at the bottom centre, i.e. at the feet.</summary>
    /// <param name="isHerald">Envoy of a kingdom or messenger of a village.</param>
    public static void Show(CreatureSprite sprite, Resident person, bool isStranger, bool isMerchant, bool isHerald)
    {
        int row = person.Look / SheetColumns % SheetColumns + 1;
        int column = person.Look % SheetColumns + 1;
        int cleanColumn = CleanColumns[person.Look % CleanColumns.Length];
        if (isMerchant) Show(sprite, "characters/merchants", CharacterSize, row, MerchantColumns[person.Look % MerchantColumns.Length]);
        else if (isHerald) Show(sprite, "characters/envoys", CharacterSize, row, EnvoyColumns[person.Look % EnvoyColumns.Length]);
        else if (isStranger) Show(sprite, "characters/strangers", CharacterSize, row, cleanColumn);
        else if (person is { IsLeader: true, IsFemale: true }) Show(sprite, "characters/leader_female", CharacterSize, row: 4, column: 2);
        else if (person.IsLeader) Show(sprite, "characters/leader", CharacterSize, row: 2, column: 1);
        else if (GetUniform(person) is var uniform && uniform != SoldierKind.None) Show(sprite, uniform == SoldierKind.Archer ? "characters/archers" : "characters/swordsmen", CharacterSize, row, column);
        else if (person.IsFemale) Show(sprite, "characters/villagers_female", CharacterSize, row, cleanColumn);
        else Show(sprite, "characters/villagers", CharacterSize, row, column);
    }

    /// <summary>Animals face right in these images.</summary>
    public static void Show(Sprite2D sprite, Enemy enemy)
    {
        if (enemy is Bandit bandit)
        {
            // The sixth column is clean only from the third row on.
            int row = bandit.Look / SheetColumns % SheetColumns + 1;
            int column = BanditColumns[bandit.Look % BanditColumns.Length];
            Show(sprite, "characters/bandits", CharacterSize, row, column == 6 && row < 3 ? 1 : column);
        }
        else if (enemy is Defender defender) ShowDefender(sprite, defender);
        else if (enemy is not Animal animal) throw new ArgumentOutOfRangeException(nameof(enemy));
        else if (animal.Kind == AnimalKind.Bear) Show(sprite, "animals/bears", CharacterSize, row: 8, column: animal.Id % SheetColumns + 1);
        else
        {
            (int row, int column) = WolfPictures[animal.Id % WolfPictures.Length];
            Show(sprite, "animals/wolves", CharacterSize, row, column);
        }
    }

    /// <summary>Slightly reddish, to tell them apart from your own people in a melee.</summary>
    private static void ShowDefender(Sprite2D sprite, Defender defender)
    {
        int row = defender.Look / SheetColumns % SheetColumns + 1, column = defender.Look % SheetColumns + 1;
        if (defender.Weapon == Weapon.Sword) Show(sprite, "characters/swordsmen", CharacterSize, row, column);
        else if (defender.Weapon == Weapon.Bow) Show(sprite, "characters/archers_green", CharacterSize, row, column);
        else ShowVillager(sprite, defender.Look, defender.IsFemale);
        sprite.Modulate = DefenderColor;
    }

    /// <summary>Member of an army of a foreign kingdom, tinted in its colour.</summary>
    public static void ShowMarcher(Sprite2D sprite, Weapon weapon, int look, Color kingdom)
    {
        int row = look / SheetColumns % SheetColumns + 1, column = look % SheetColumns + 1;
        if (weapon == Weapon.None) ShowVillager(sprite, look, isFemale: look % 2 == 0);
        else Show(sprite, weapon == Weapon.Sword ? "characters/swordsmen" : "characters/archers_green", CharacterSize, row, column);
        sprite.Modulate = Colors.White.Lerp(kingdom, MarcherTint);
    }

    /// <summary>The reference point is at the bottom centre.</summary>
    /// <param name="isActive">Whether the fire burns or the charcoal kiln smokes.</param>
    /// <param name="visiblePart">Visible share from the bottom, for construction sites.</param>
    /// <param name="variant">Any number, chooses among several pictures of this kind.</param>
    public static void Show(Sprite2D sprite, StructureKind kind, bool isActive = true, float visiblePart = 1f, int variant = 0)
    {
        if (DrawnBuildings.Find(kind, variant) is { } picture)
        {
            Show(sprite, picture, StructureSize, row: 1, column: 1, visiblePart);
            return;
        }
        (string sheet, int row, int column) = Find(kind, isActive, variant);
        Show(sprite, sheet, StructureSize, row, column, visiblePart);
    }

    /// <returns>The highest point of a building seen from its foot, where smoke leaves it.</returns>
    public static Vector2 FindChimney(Texture2D? texture, Rect2 region)
    {
        if (texture is null) return Vector2.Zero;
        if (Chimneys.TryGetValue((texture, region), out Vector2 known)) return known;
        if (!Images.TryGetValue(texture, out Image? image)) Images[texture] = image = texture.GetImage();
        for (int y = 1; y < region.Size.Y; y++)
        {
            int first = -1, last = -1;
            for (int x = 1; x < region.Size.X - 1; x++)
            {
                if (image.GetPixel((int)region.Position.X + x, (int)region.Position.Y + y).A < 0.5f) continue;
                if (first < 0) first = x;
                last = x;
            }
            if (first >= 0) return Chimneys[(texture, region)] = new Vector2((first + last) / 2f - region.Size.X / 2, y - region.Size.Y);
        }
        return Chimneys[(texture, region)] = new Vector2(0, -region.Size.Y / 2);
    }

    public static void ShowWallTop(Sprite2D sprite, float visiblePart) => Show(sprite, DrawnBuildings.WallTop, StructureSize, row: 1, column: 1, visiblePart);

    /// <summary>The leader's house in the capital of a realm.</summary>
    public static void ShowRoyalHall(Sprite2D sprite) => Show(sprite, "buildings/royal_halls", StructureSize, row: 2, column: 8);

    public static void ShowCamp(Sprite2D sprite) => Show(sprite, "buildings/bandit_camps", StructureSize, row: 1, column: 4);

    /// <summary>House of a neighbouring village, with its own style per biome.</summary>
    /// <param name="variant">Any number, chooses among several houses of this style.</param>
    /// <param name="isInhabited">Abandoned houses are dark and grey.</param>
    public static void ShowNeighborHouse(Sprite2D sprite, Biome biome, int variant, bool isInhabited)
    {
        (string sheet, (int Row, int Column)[] houses) = biome switch
        {
            Biome.Grassland => ("buildings/huts", GrasslandHouses),
            Biome.Mountains => ("buildings/mountain_houses", MountainHouses),
            Biome.Snow => ("buildings/snow_houses", SnowHouses),
            _ => ("buildings/desert_houses", DesertHouses),
        };
        (int row, int column) = houses[variant % houses.Length];
        Show(sprite, sheet, StructureSize, row, column);
        sprite.SelfModulate = isInhabited ? Colors.White : new Color(0.45f, 0.42f, 0.42f);
    }

    /// <summary>Resident of a neighbouring village.</summary>
    public static void ShowVillager(Sprite2D sprite, int look, bool isFemale)
    {
        int row = look / SheetColumns % SheetColumns + 1;
        if (isFemale) Show(sprite, "characters/villagers_female", CharacterSize, row, CleanColumns[look % CleanColumns.Length]);
        else Show(sprite, "characters/villagers", CharacterSize, row, look % SheetColumns + 1);
    }

    /// <summary>King or queen in twice their size for the panels. The same ruler always looks the same.</summary>
    public static Texture2D GetPortrait(Ruler ruler)
    {
        (string sheet, (int Row, int Column)[] pictures) = ruler.IsFemale ? ("characters/queens", QueenPictures) : ("characters/kings", KingPictures);
        // Not GetHashCode, which differs with every start of the game.
        (int row, int column) = pictures[ruler.Name.Sum(letter => letter) % pictures.Length];
        if (Portraits.TryGetValue((sheet, row, column), out Texture2D? portrait)) return portrait;
        return Portraits[(sheet, row, column)] = Style.ToTexture(Load(sheet).GetImage().GetRegion((Rect2I)Region(CharacterSize, row, column)));
    }

    /// <summary>A building in twice its size for the build menu.</summary>
    public static Texture2D CreateIcon(StructureKind kind)
    {
        Image image;
        if (DrawnBuildings.Find(kind, variant: 0) is { } picture) image = picture.GetImage();
        else
        {
            (string sheet, int row, int column) = Find(kind, isActive: true, variant: 0);
            image = Load(sheet).GetImage().GetRegion((Rect2I)Region(StructureSize, row, column));
        }
        return Style.ToTexture(image);
    }

    /// <summary>Rocks, iron and gold ore, one source per type with the number from <see cref="Deposit"/>.</summary>
    public static TileSet CreateDepositTileSet()
    {
        var tileSet = new TileSet { TileSize = new Vector2I(CharacterSize, CharacterSize) };
        foreach ((Deposit kind, string sheet, int[] columns) in DepositSheets)
        {
            var source = new TileSetAtlasSource { Texture = Load(sheet), TextureRegionSize = tileSet.TileSize };
            foreach (int column in columns)
            {
                for (int row = 0; row < SheetColumns; row++)
                {
                    source.CreateTile(new Vector2I(column - 1, row));
                }
            }
            tileSet.AddSource(source, (int)kind);
        }
        return tileSet;
    }

    /// <returns>One of the clean tiles of this deposit.</returns>
    public static Vector2I PickDepositTile(Deposit kind, int variant)
    {
        int[] columns = Array.Find(DepositSheets, s => s.Kind == kind).Columns;
        return new Vector2I(columns[variant % columns.Length] - 1, variant / columns.Length % SheetColumns);
    }

    /// <summary>Arrow above the selection, its tip points at the reference point.</summary>
    public static Polygon2D CreateMarker() => new()
    {
        Polygon = [new(-3, -4), new(3, -4), new(0, 0)],
        Color = Colors.Gold,
        ZIndex = 1,
        Visible = false,
    };

    /// <summary>Speech bubble above a stranger's head.</summary>
    public static Sprite2D CreateBubble() => new()
    {
        Texture = Draw(
            ".OOOOOOO.",
            "OWWWWWWWO",
            "OWOWOWOWO",
            "OWWWWWWWO",
            ".OOWOOOO.",
            "..OO....."),
        Position = new Vector2(3.5f, -CharacterSize - 4),
        ZIndex = 1,
    };

    /// <summary>Coin above a merchant's head.</summary>
    public static Sprite2D CreateCoin() => new()
    {
        Texture = Draw(
            "..OOO..",
            ".OYYYO.",
            "OYYOYYO",
            "OYYOYYO",
            "OYYOYYO",
            ".OYYYO.",
            "..OOO.."),
        Position = new Vector2(0.5f, -CharacterSize - 4.5f),
        ZIndex = 1,
    };

    /// <summary>Lock above a captive's head.</summary>
    public static Sprite2D CreateLock() => new()
    {
        Texture = Draw(
            "..OOO..",
            ".O...O.",
            ".O...O.",
            "OOOOOOO",
            "OYYOYYO",
            "OYYOYYO",
            "OOOOOOO"),
        Position = new Vector2(0.5f, -CharacterSize - 4.5f),
        ZIndex = 1,
    };

    /// <summary>Drop above the head of someone who is ill.</summary>
    public static Sprite2D CreateIllness() => new()
    {
        Texture = Draw(
            "...O...",
            "..OGO..",
            "..OGO..",
            ".OGGGO.",
            ".OGWGO.",
            ".OGGGO.",
            "..OOO.."),
        Position = new Vector2(0.5f, -CharacterSize - 4.5f),
        ZIndex = 1,
    };

    /// <summary>Banner of a realm. The reference point is at the bottom centre.</summary>
    public static Sprite2D CreateBanner() => new() { Offset = new Vector2(0, -CharacterSize / 2f), Visible = false };

    /// <summary>Banner with coloured cloth. Pole, tip and outline keep their colours.</summary>
    public static Texture2D GetBanner(Color color)
    {
        if (Banners.TryGetValue(color, out Texture2D? banner)) return banner;
        Image image = Load("items/banners").GetImage().GetRegion((Rect2I)Region(CharacterSize, row: 8, column: 3));
        for (int y = 0; y < image.GetHeight(); y++)
        {
            for (int x = 0; x < image.GetWidth(); x++)
            {
                Color pixel = image.GetPixel(x, y);
                // The cloth is white to light grey, everything else is dark or strongly coloured.
                if (pixel is { A: > 0.5f, V: > 0.6f, S: < 0.2f }) image.SetPixel(x, y, pixel * color);
            }
        }
        return Banners[color] = ImageTexture.CreateFromImage(image);
    }

    /// <summary>Loaded donkey following a carrier. Faces right.</summary>
    /// <param name="look">Any number, determines the appearance.</param>
    public static Sprite2D CreateDonkey(int look)
    {
        var sprite = new Sprite2D();
        int row = look / DonkeyColumns.Length % DonkeyRows + 1;
        Show(sprite, "animals/donkeys", CharacterSize, row, DonkeyColumns[look % DonkeyColumns.Length]);
        return sprite;
    }

    /// <summary>Shows where the leader is heading.</summary>
    public static Sprite2D CreateTarget() => new()
    {
        Texture = Draw(
            "YY...YY",
            "Y.....Y",
            ".......",
            "...Y...",
            ".......",
            "Y.....Y",
            "YY...YY"),
        ZIndex = 1,
        Visible = false,
    };

    private static Texture2D Draw(params string[] rows)
    {
        Image image = Image.CreateEmpty(rows[0].Length, rows.Length, false, Image.Format.Rgba8);
        for (int y = 0; y < rows.Length; y++)
        {
            for (int x = 0; x < rows[y].Length; x++)
            {
                Color? color = rows[y][x] switch { 'O' => Color.FromHtml("33222a"), 'W' => Colors.White, 'Y' => Colors.Gold, 'G' => Color.FromHtml("8fc24a"), _ => null };
                if (color is { } c) image.SetPixel(x, y, c);
            }
        }
        return ImageTexture.CreateFromImage(image);
    }

    private static (string Sheet, int Row, int Column) Find(StructureKind kind, bool isActive, int variant)
    {
        if (!Varieties.TryGetValue(kind, out (string Sheet, (int Row, int Column)[] Pictures) variety)) return Find(kind, isActive);
        (int row, int column) = variety.Pictures[variant % variety.Pictures.Length];
        return (variety.Sheet, row, column);
    }

    private static (string Sheet, int Row, int Column) Find(StructureKind kind, bool isActive) => kind switch
    {
        StructureKind.Campfire => isActive ? ("buildings/campfires", 4, 1) : ("buildings/campfires", 2, 6),
        StructureKind.LeaderHouse => ("buildings/leader_houses", 4, 6),
        StructureKind.HunterLodge => ("buildings/hunter_lodges", 1, 1),
        StructureKind.Workshop => ("buildings/workshops", 5, 4),
        StructureKind.CharcoalKiln => isActive ? ("buildings/charcoal_kilns", 1, 4) : ("buildings/charcoal_kilns", 8, 7),
        StructureKind.Bakery => ("buildings/bakeries", 1, 7),
        StructureKind.Quarry => ("buildings/quarries", 5, 5),
        StructureKind.Mine => ("buildings/mines", 4, 7),
        StructureKind.Smithy => ("buildings/smithies", 2, 2),
        StructureKind.Barracks => ("buildings/barracks", 6, 4),
        StructureKind.TradingPost => ("buildings/trading_posts", 8, 4),
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    private static void Show(Sprite2D sprite, string sheet, int size, int row, int column, float visiblePart = 1f) => Show(sprite, Load(sheet), size, row, column, visiblePart);

    private static void Show(Sprite2D sprite, Texture2D texture, int size, int row, int column, float visiblePart)
    {
        int height = Math.Clamp((int)(size * visiblePart), 1, size);
        Rect2 region = Region(size, row, column);
        sprite.Texture = texture;
        sprite.RegionEnabled = true;
        sprite.RegionRect = new Rect2(region.Position.X, region.End.Y - height, size, height);
        sprite.Centered = false;
        sprite.Offset = new Vector2(-size / 2f, -height);
    }

    private static Texture2D Load(string sheet) => GD.Load<Texture2D>($"res://assets/{sheet}.png");

    private static Rect2 Region(int size, int row, int column) => new((column - 1) * size, (row - 1) * size, size, size);
}
