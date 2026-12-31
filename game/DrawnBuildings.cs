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

    private static readonly Dictionary<StructureKind, Texture2D> Pictures = [];

    /// <returns>The picture, or null if this kind has a sheet.</returns>
    public static Texture2D? Find(StructureKind kind)
    {
        if (Pictures.TryGetValue(kind, out Texture2D? known)) return known;
        Action<Canvas>? draw = kind switch
        {
            StructureKind.Well => DrawWell,
            StructureKind.Healer => DrawHealer,
            _ => null,
        };
        if (draw is null) return null;
        var canvas = new Canvas();
        draw(canvas);
        return Pictures[kind] = canvas.ToTexture();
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
