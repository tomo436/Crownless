using System;
using System.Collections.Generic;
using Crownless.Simulation.World;
using Godot;

namespace Crownless;

/// <summary>Buildings drawn by this code pixel by pixel, for all kinds without a sheet in assets/. 32 by 32 pixels, standing on the lower edge.</summary>
public static class DrawnBuildings
{
    private const int Size = 32;

    private static readonly Color Outline = Color.FromHtml("33222a");
    private static readonly Color Wood = Color.FromHtml("8a5a3b"), DarkWood = Color.FromHtml("654130");
    private static readonly Color Plaster = Color.FromHtml("e0cca2"), DarkPlaster = Color.FromHtml("c4ab7f");
    private static readonly Color Stone = Color.FromHtml("a3a1a6"), DarkStone = Color.FromHtml("7b7983");
    private static readonly Color Water = Color.FromHtml("4f8fc0");
    private static readonly Color GreenRoof = Color.FromHtml("6d9a4a"), DarkGreenRoof = Color.FromHtml("4f7638");
    private static readonly Color Thatch = Color.FromHtml("cf9d45"), DarkThatch = Color.FromHtml("a87830");
    private static readonly Color Light = Color.FromHtml("f6d776");

    private static readonly Color RedRoof = Color.FromHtml("b5533c"), DarkRedRoof = Color.FromHtml("8c3b2e");
    private static readonly Color BlueRoof = Color.FromHtml("56729c"), DarkBlueRoof = Color.FromHtml("3f5578");
    private static readonly Color Wool = Color.FromHtml("efe9dc"), PaleStone = Color.FromHtml("bcbabd");

    /// <summary>Roofs of townhouses.</summary>
    private static readonly (Color Roof, Color Shade)[] Roofs = [(RedRoof, DarkRedRoof), (BlueRoof, DarkBlueRoof), (Thatch, DarkThatch), (GreenRoof, DarkGreenRoof)];

    private static readonly Dictionary<(StructureKind, int), Texture2D> Pictures = [];
    private static Texture2D? _wallTop;

    /// <summary>A piece of wall with another one directly in front of it, so that only its walkway is visible.</summary>
    public static Texture2D WallTop
    {
        get
        {
            if (_wallTop is not null) return _wallTop;
            var canvas = new Canvas();
            DrawWall(canvas, isFrontVisible: false);
            return _wallTop = canvas.ToTexture();
        }
    }

    /// <param name="variant">Any number, only townhouses come in several colours.</param>
    /// <returns>The picture, or null if this kind has a sheet.</returns>
    public static Texture2D? Find(StructureKind kind, int variant)
    {
        variant = kind == StructureKind.Townhouse ? variant % Roofs.Length : 0;
        if (Pictures.TryGetValue((kind, variant), out Texture2D? known)) return known;
        Action<Canvas>? draw = kind switch
        {
            StructureKind.Well => DrawWell,
            StructureKind.Healer => DrawHealer,
            StructureKind.Townhouse => c => DrawTownhouse(c, Roofs[variant].Roof, Roofs[variant].Shade),
            StructureKind.Pasture => DrawPasture,
            StructureKind.Weaver => DrawWeaver,
            StructureKind.Chapel => DrawChapel,
            StructureKind.Watchtower => DrawWatchtower,
            StructureKind.Wall => c => DrawWall(c, isFrontVisible: true),
            _ => null,
        };
        if (draw is null) return null;
        var canvas = new Canvas();
        draw(canvas);
        return Pictures[(kind, variant)] = canvas.ToTexture();
    }

    private static void DrawWell(Canvas c)
    {
        // Posts and a small thatched roof
        c.Box(8, 10, 3, 13, Wood);
        c.Box(21, 10, 3, 13, Wood);
        c.Roof(4, 28, 2, 11, Thatch, DarkThatch);
        // Rope and bucket
        c.Fill(15, 12, 1, 6, Outline);
        c.Box(13, 17, 6, 5, DarkWood);
        // Ring of stones with water inside
        c.Box(6, 20, 20, 11, Stone);
        c.Fill(8, 21, 16, 2, Water);
        c.Bricks(7, 24, 18, 6, Stone, DarkStone);
    }

    private static void DrawHealer(Canvas c)
    {
        c.Box(4, 15, 24, 16, Plaster);
        c.Fill(5, 28, 22, 2, DarkPlaster);
        c.Beams(4, 15, 24, 16, Wood);
        c.Roof(1, 31, 3, 16, GreenRoof, DarkGreenRoof);
        c.Box(13, 21, 6, 10, DarkWood);
        c.Window(7, 20, Light);
        // Bundles of herbs hang next to the door.
        foreach (int x in new[] { 21, 24 })
        {
            c.Fill(x, 18, 1, 2, Outline);
            c.Fill(x - 1, 20, 3, 4, DarkGreenRoof);
            c.Fill(x, 20, 1, 3, GreenRoof);
        }
        // Chimney with a little smoke
        c.Box(23, 2, 4, 7, Stone);
        c.Fill(25, 0, 2, 1, new Color(1, 1, 1, 0.6f));
    }

    private static void DrawTownhouse(Canvas c, Color roof, Color shade)
    {
        // Ground floor of stone, two floors with timber frames above
        c.Box(4, 22, 24, 9, Stone);
        c.Bricks(5, 23, 22, 7, Stone, DarkStone);
        c.Box(3, 10, 26, 13, Plaster);
        c.Beams(3, 10, 26, 13, Wood);
        c.Roof(1, 31, 0, 11, roof, shade);
        c.Box(13, 23, 6, 8, DarkWood);
        foreach (int x in new[] { 6, 14, 22 }) c.Window(x, 12, Light);
        foreach (int x in new[] { 6, 22 }) c.Window(x, 24, Light);
    }

    private static void DrawPasture(Canvas c)
    {
        // Open shed with hay
        c.Box(3, 9, 18, 14, DarkWood);
        c.Fill(4, 16, 16, 6, Thatch);
        c.Fill(4, 19, 16, 1, DarkThatch);
        c.Box(3, 9, 3, 14, Wood);
        c.Box(18, 9, 3, 14, Wood);
        c.Roof(0, 24, 1, 11, Thatch, DarkThatch);
        // Fence
        c.Fill(0, 25, 32, 1, Outline);
        c.Fill(0, 26, 32, 1, Wood);
        c.Fill(0, 27, 32, 1, Outline);
        for (int x = 0; x < 32; x += 6) c.Box(x, 22, 3, 9, Wood);
        // A sheep looks over the fence.
        c.Box(22, 17, 8, 6, Wool);
        c.Box(27, 15, 4, 4, Outline);
    }

    private static void DrawWeaver(Canvas c)
    {
        c.Box(3, 14, 26, 17, Plaster);
        c.Fill(4, 28, 24, 2, DarkPlaster);
        c.Beams(3, 14, 26, 17, Wood);
        c.Roof(0, 32, 2, 15, BlueRoof, DarkBlueRoof);
        c.Box(6, 21, 6, 10, DarkWood);
        // Dyed cloth hangs out to dry.
        c.Fill(14, 19, 13, 1, Outline);
        c.Fill(15, 20, 3, 8, RedRoof);
        c.Fill(19, 20, 3, 7, Wool);
        c.Fill(23, 20, 3, 8, BlueRoof);
    }

    private static void DrawChapel(Canvas c)
    {
        // Nave
        c.Box(10, 15, 20, 16, Stone);
        c.Bricks(11, 16, 18, 14, PaleStone, Stone);
        c.Roof(8, 32, 6, 17, DarkWood, Outline);
        // Tower with a bell
        c.Box(2, 9, 11, 22, Stone);
        c.Bricks(3, 10, 9, 20, PaleStone, Stone);
        c.Roof(1, 14, 0, 10, DarkBlueRoof, Outline);
        c.Box(5, 12, 5, 6, Outline);
        c.Fill(6, 14, 3, 2, Light);
        c.Fill(7, 16, 1, 1, Light);
        c.Box(5, 23, 5, 8, DarkWood);
        foreach (int x in new[] { 16, 23 }) c.Box(x, 19, 4, 8, BlueRoof);
    }

    private static void DrawWatchtower(Canvas c)
    {
        c.Box(9, 13, 14, 18, Stone);
        c.Bricks(10, 14, 12, 16, Stone, DarkStone);
        c.Box(14, 24, 5, 7, DarkWood);
        c.Fill(15, 17, 2, 4, Outline);
        // Platform under a roof
        c.Box(6, 9, 20, 6, Wood);
        c.Fill(8, 5, 2, 5, DarkWood);
        c.Fill(22, 5, 2, 5, DarkWood);
        c.Fill(10, 6, 12, 3, Outline);
        c.Roof(4, 28, 0, 7, RedRoof, DarkRedRoof);
    }

    /// <summary>Without an outline on the sides, so that neighbouring pieces form one wall.</summary>
    private static void DrawWall(Canvas c, bool isFrontVisible)
    {
        c.Fill(0, 0, 32, 32, PaleStone);
        for (int x = 0; x < 32; x += 8) c.Fill(x, 0, 1, 32, Stone);
        for (int y = 4; y < 32; y += 8) c.Fill(0, y, 32, 1, Stone);
        for (int x = 1; x < 32; x += 8) c.Box(x, 0, 5, 4, Stone);
        if (!isFrontVisible) return;
        c.Fill(0, 14, 32, 18, Stone);
        c.Bricks(0, 17, 32, 14, Stone, DarkStone);
        c.Fill(0, 16, 32, 1, Outline);
        c.Fill(0, 31, 32, 1, Outline);
        for (int x = 1; x < 32; x += 8) c.Box(x, 11, 5, 6, Stone);
    }

    private sealed class Canvas
    {
        private readonly Image _image = Image.CreateEmpty(Size, Size, false, Image.Format.Rgba8);

        public Texture2D ToTexture() => ImageTexture.CreateFromImage(_image);

        public void Fill(int left, int top, int width, int height, Color color)
        {
            for (int y = Math.Max(0, top); y < Math.Min(Size, top + height); y++)
            {
                for (int x = Math.Max(0, left); x < Math.Min(Size, left + width); x++) _image.SetPixel(x, y, color);
            }
        }

        /// <summary>Filled rectangle with an outline of one pixel.</summary>
        public void Box(int left, int top, int width, int height, Color color)
        {
            Fill(left, top, width, height, Outline);
            Fill(left + 1, top + 1, width - 2, height - 2, color);
        }

        public void Window(int left, int top, Color color) => Box(left, top, 4, 5, color);

        /// <summary>Timber frame inside a box of the same size.</summary>
        public void Beams(int left, int top, int width, int height, Color color)
        {
            Fill(left + 1, top + 1, 1, height - 2, color);
            Fill(left + width - 2, top + 1, 1, height - 2, color);
            Fill(left + 1, top + height / 2, width - 2, 1, color);
        }

        /// <summary>Roof that gets wider towards the bottom, with rows of shingles.</summary>
        public void Roof(int left, int right, int top, int bottom, Color color, Color shade)
        {
            int slope = Math.Min(bottom - top, (right - left) / 2 - 3);
            for (int y = top; y < bottom; y++)
            {
                int inset = slope * (bottom - 1 - y) / Math.Max(1, bottom - 1 - top);
                Fill(left + inset, y, right - left - 2 * inset, 1, Outline);
                if (y == top || y == bottom - 1) continue;
                Fill(left + inset + 1, y, right - left - 2 * inset - 2, 1, (y - top) % 3 == 0 ? shade : color);
            }
        }

        public void Bricks(int left, int top, int width, int height, Color color, Color joint)
        {
            Fill(left, top, width, height, color);
            for (int y = 0; y < height; y++)
            {
                if (y % 3 == 2) Fill(left, top + y, width, 1, joint);
                else
                {
                    for (int x = y / 3 % 2 * 3; x < width; x += 6) Fill(left + x, top + y, 1, 1, joint);
                }
            }
        }
    }
}
