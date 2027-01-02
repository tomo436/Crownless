using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Crownless.Simulation.Time;
using Crownless.Simulation.World;
using Godot;

namespace Crownless;

/// <summary>
/// Mountains with real height. Every stretch of cliffs is turned into a landscape of peaks and ridges, which is then drawn at a slant from the south:
/// high ground hides what lies behind it, slopes facing west are bright, and a shadow falls on the land in the east.
/// The pictures are computed once. They hold brightness and height instead of colours, so that the shader can move the snow line with the seasons.
/// </summary>
public partial class Mountains : Node2D
{
    private const int TileSize = WorldView.TileSize;

    /// <summary>Tiles per side of a picture, and the surroundings that matter for it, in pixels.</summary>
    private const int ChunkTiles = 32, ChunkSize = ChunkTiles * TileSize, Margin = 208, Window = ChunkSize + 2 * Margin;

    /// <summary>How many tiles above its own place a summit can appear. Trees reach one tile to the side.</summary>
    private const int MaxRise = 13, TreeReach = 1;

    /// <summary>The opacity also tells from how many tiles further down a pixel comes.</summary>
    private const int OpacityPerTile = 8;

    private const int Tones = 7;
    private static readonly Color Back = Colors.White;

    private static (int World, Texture2D[] Pictures)? _known;

    private readonly WorldMap _map;
    private readonly ShaderMaterial _material = new() { Shader = GD.Load<Shader>("res://game/world/terrain/mountains.gdshader") };

    /// <param name="objects">Sorts by depth. The summits are added here, so that people disappear behind them.</param>
    public Mountains(WorldMap map, Node2D objects)
    {
        _map = map;
        ZIndex = -1;
        Material = _material;
        List<(int X, int Y)> chunks = Enumerable.Range(0, (map.Height + ChunkTiles - 1) / ChunkTiles)
            .SelectMany(y => Enumerable.Range(0, (map.Width + ChunkTiles - 1) / ChunkTiles).Select(x => (x, y)))
            .Where(c => IsNearCliff(c.x, c.y)).ToList();
        Texture2D[] pictures = GetPictures(map, chunks);
        for (int i = 0; i < chunks.Count; i++)
        {
            Texture2D picture = pictures[i];
            var corner = new Vector2(chunks[i].X, chunks[i].Y) * ChunkSize;
            AddChild(new Slice(picture, [(new Rect2(0, 0, ChunkSize, ChunkSize), Back)]) { Position = corner, UseParentMaterial = true });
            AddSummits(objects, picture, chunks[i].X * ChunkTiles, chunks[i].Y * ChunkTiles);
        }
    }

    // Godot needs a constructor without parameters.
    private Mountains() : this(new WorldMap(1, 1, 0), new Node2D()) { }

    /// <summary>Cliffs never change, so loading a game of the same world again needs no new pictures.</summary>
    private static Texture2D[] GetPictures(WorldMap map, List<(int X, int Y)> chunks)
    {
        var hash = new HashCode();
        hash.Add(map.Seed);
        for (int y = 0; y < map.Height; y++)
        {
            for (int x = 0; x < map.Width; x++)
            {
                if (IsCliff(map, x, y)) hash.Add(y * map.Width + x);
            }
        }
        int world = hash.ToHashCode();
        if (_known is { } known && known.World == world) return known.Pictures;

        var pictures = new byte[chunks.Count][];
        Parallel.For(0, chunks.Count, i => pictures[i] = new Relief(map, chunks[i].X * ChunkSize, chunks[i].Y * ChunkSize).Draw());
        var textures = pictures.Select(p => (Texture2D)ImageTexture.CreateFromImage(Image.CreateFromData(ChunkSize, ChunkSize, false, Image.Format.Rgba8, p))).ToArray();
        _known = (world, textures);
        return textures;
    }

    public void Show(GameDate date)
    {
        _material.SetShaderParameter("from_snow_line", GetSnowLine(SeasonMaterial.GetPrevious(date.Season)));
        _material.SetShaderParameter("to_snow_line", GetSnowLine(date.Season));
        _material.SetShaderParameter("blend", SeasonMaterial.GetBlend(date));
    }

    /// <summary>In pixels above the ground.</summary>
    private static float GetSnowLine(Season season) => season switch { Season.Winter => 4, Season.Summer => 118, _ => 92 };

    private bool IsNearCliff(int chunkX, int chunkY)
    {
        // Summits reach into the picture above, shadows into the one to the right.
        for (int y = chunkY * ChunkTiles; y < (chunkY + 1) * ChunkTiles + MaxRise; y++)
        {
            for (int x = chunkX * ChunkTiles - MaxRise; x < (chunkX + 1) * ChunkTiles; x++)
            {
                if (IsCliff(_map, x, y)) return true;
            }
        }
        return false;
    }

    private static bool IsCliff(WorldMap map, int x, int y) => map.Contains(x, y) && map.GetTerrain(x, y) == Terrain.Cliff;

    /// <summary>
    /// Where somebody can stand close to a mountain, it is drawn a second time, row by row from back to front. So it hides what is behind it and nothing else.
    /// </summary>
    private void AddSummits(Node2D objects, Texture2D picture, int left, int top)
    {
        for (int row = top; row < top + ChunkTiles + MaxRise; row++)
        {
            var parts = new List<(Rect2 Part, Color Mark)>();
            for (int x = left; x < left + ChunkTiles; x++)
            {
                int start = x;
                while (x < left + ChunkTiles && IsCliff(_map, x, row) && IsNearOpenGround(x, row)) x++;
                if (x == start) continue;
                for (int rise = 0; rise <= MaxRise; rise++)
                {
                    if (row - rise < top || row - rise >= top + ChunkTiles) continue;
                    parts.Add((new Rect2((start - left) * TileSize, (row - rise - top) * TileSize, (x - start) * TileSize, TileSize), new Color(0, rise / 16f, 0)));
                }
            }
            if (parts.Count == 0) continue;
            // In front of everybody in the row behind, but behind everybody in the same row
            float depth = row * TileSize + 1;
            objects.AddChild(new Slice(picture, parts) { Position = new Vector2(left * TileSize, depth), Shift = top * TileSize - depth, Material = _material });
        }
    }

    private bool IsNearOpenGround(int x, int row)
    {
        for (int y = row - MaxRise; y < row; y++)
        {
            for (int near = x - TreeReach; near <= x + TreeReach; near++)
            {
                if (!IsCliff(_map, near, y)) return true;
            }
        }
        return false;
    }

    /// <summary>Parts of a picture at their place, each with a mark for the shader.</summary>
    private sealed partial class Slice(Texture2D picture, List<(Rect2 Part, Color Mark)> parts) : Node2D
    {
        private Slice() : this(new PlaceholderTexture2D(), []) { }

        /// <summary>How far above its own position the picture begins. The position decides about the depth.</summary>
        public float Shift { get; init; }

        public override void _Draw()
        {
            foreach ((Rect2 part, Color mark) in parts) DrawTextureRectRegion(picture, new Rect2(part.Position + new Vector2(0, Shift), part.Size), part, mark);
        }
    }

    /// <summary>Height of the land around one picture and its view from the south.</summary>
    private sealed class Relief
    {
        private const int Far = 255;

        /// <summary>One more pixel on every side, for the outline.</summary>
        private const int Canvas = ChunkSize + 2;

        private const byte ShadowOpacity = 76;

        /// <summary>Distance between two peaks, in pixels.</summary>
        private const int PeakDistance = 38;

        /// <summary>How far the foot may lie beside the edge of the tiles, to both sides together.</summary>
        private const float Bend = 15;

        /// <summary>How much the sunlight descends per pixel.</summary>
        private const float SunDescent = 1.15f;

        private readonly WorldMap _map;
        private readonly int _left, _top;
        private readonly float[] _heights = new float[Window * Window];

        public Relief(WorldMap map, int left, int top)
        {
            (_map, _left, _top) = (map, left - Margin, top - Margin);
            float[] inside = Measure((x, y) => !IsCliff(map, x, y));
            float[] deposits = Measure((x, y) => map.Contains(x, y) && map.GetDeposit(new TilePos(x, y)) != Deposit.None);
            for (int i = 0; i < _heights.Length; i++)
            {
                int x = _left + i % Window, y = _top + i / Window;
                // Bent, so that the foot does not follow the straight edges of the tiles.
                int bentX = Math.Clamp(i % Window + (int)(Bend * (Smooth(x / 15f, y / 11f, 13) - 0.5f)), 0, Window - 1);
                int bentY = Math.Clamp(i / Window + (int)(Bend * (Smooth(x / 12f, y / 15f, 14) - 0.5f)), 0, Window - 1);
                float depth = inside[bentY * Window + bentX];
                if (depth > 0) _heights[i] = GetHeight(x, y, depth, deposits[i]);
            }
        }

        /// <returns>The distance of every pixel to the nearest tile of this kind.</returns>
        private float[] Measure(Func<int, int, bool> isGoal)
        {
            var distances = new float[Window * Window];
            for (int y = 0; y < Window; y++)
            {
                for (int x = 0; x < Window; x++)
                {
                    bool isSameTile = x > 0 && (_left + x) % TileSize != 0;
                    distances[y * Window + x] = isSameTile ? distances[y * Window + x - 1] : isGoal(Mathf.FloorToInt((_left + x) / (float)TileSize), Mathf.FloorToInt((_top + y) / (float)TileSize)) ? 0 : Far;
                }
            }
            const float straight = 0.96f, diagonal = 1.36f;
            for (int y = 0; y < Window; y++)
            {
                for (int x = 0; x < Window; x++) Relax(x, y, -1);
            }
            for (int y = Window - 1; y >= 0; y--)
            {
                for (int x = Window - 1; x >= 0; x--) Relax(x, y, 1);
            }
            return distances;

            void Relax(int x, int y, int step)
            {
                int i = y * Window + x;
                float best = distances[i];
                if (best == 0) return;
                bool hasColumn = x + step is >= 0 and < Window, hasOther = x - step is >= 0 and < Window;
                if (hasColumn) best = Math.Min(best, distances[i + step] + straight);
                if (y + step is >= 0 and < Window)
                {
                    int row = i + step * Window;
                    best = Math.Min(best, distances[row] + straight);
                    if (hasColumn) best = Math.Min(best, distances[row + step] + diagonal);
                    if (hasOther) best = Math.Min(best, distances[row - step] + diagonal);
                }
                distances[i] = best;
            }
        }

        private float GetHeight(int x, int y, float inside, float toDeposit)
        {
            float depth = inside - 3 * Smooth(x / 4f, y / 4f, 1);
            if (depth <= 0) return 0;
            float wall = Math.Min(depth * 3, 9);
            // Stone and ore right behind a mountain should stay visible.
            float calm = Math.Clamp(toDeposit / 90, 0.25f, 1);
            float slope = Math.Min(depth, 48) * (0.2f + 1.75f * GetPeak(x, y, PeakDistance, 52, 3)) * calm;
            // In the middle of a broad range the highest summits rise.
            slope += Math.Clamp(depth - 30, 0, 80) * (0.15f + 0.95f * GetPeak(x, y, 2.6f * PeakDistance, 130, 40));
            // Crags on the slopes
            return wall + slope + Math.Min(1, depth / 10) * (11 * GetPeak(x, y, 15, 17, 20) + 4 * GetPeak(x, y, 7, 8, 30));
        }

        /// <summary>Pyramids whose edges are bent by noise. From 0 in the valleys to 1 at the highest summits.</summary>
        private float GetPeak(int x, int y, float distance, float width, int layer)
        {
            float bentX = x + distance * (0.42f * (Smooth(x / distance * 2.2f, y / distance * 2.9f, layer) - 0.5f) + 0.13f * (Smooth(x / distance * 6, y / distance * 7, layer + 1) - 0.5f));
            float bentY = y + distance * 0.32f * (Smooth(x / distance * 2.5f, y / distance * 2.5f, layer + 2) - 0.5f);
            int cellX = Mathf.FloorToInt(bentX / distance), cellY = Mathf.FloorToInt(bentY / distance);
            float best = 0;
            for (int cy = cellY - 1; cy <= cellY + 1; cy++)
            {
                for (int cx = cellX - 1; cx <= cellX + 1; cx++)
                {
                    float peakX = (cx + 0.15f + 0.7f * Hash(cx, cy, layer + 3)) * distance, peakY = (cy + 0.15f + 0.7f * Hash(cx, cy, layer + 4)) * distance;
                    float size = 0.5f + 0.5f * Hash(cx, cy, layer + 5);
                    best = Math.Max(best, size - (MathF.Abs(bentX - peakX) + 0.8f * MathF.Abs(bentY - peakY)) / width);
                }
            }
            return best;
        }

        /// <returns>Brightness, height, unevenness of the snow line and opacity of every pixel. Shadows on the ground have no brightness.</returns>
        public byte[] Draw()
        {
            var picture = new byte[Canvas * Canvas * 4];
            var shade = new float[Window];
            var lastShade = new float[Window];
            for (int x = 1; x < Window - 1; x++)
            {
                // The sun stands in the west and a little in the south.
                for (int y = 0; y < Window; y++) shade[y] = Math.Max(_heights[y * Window + x], lastShade[Math.Min(y + (x % 3 == 0 ? 1 : 0), Window - 1)] - SunDescent);
                if (x is >= Margin - 1 and <= Margin + ChunkSize) DrawColumn(picture, x, shade);
                (shade, lastShade) = (lastShade, shade);
            }
            return Trim(picture);
        }

        /// <summary>Gives the mountains the same dark outline as buildings and trees, and cuts off the rim that was only needed for it.</summary>
        private static byte[] Trim(byte[] picture)
        {
            var trimmed = new byte[ChunkSize * ChunkSize * 4];
            for (int y = 1; y <= ChunkSize; y++)
            {
                int from = (y * Canvas + 1) * 4, to = (y - 1) * ChunkSize * 4;
                Array.Copy(picture, from, trimmed, to, ChunkSize * 4);
                for (int i = 3; i < ChunkSize * 4; i += 4)
                {
                    int p = from + i;
                    bool isRim = picture[p] > ShadowOpacity && (picture[p - 4] <= ShadowOpacity || picture[p + 4] <= ShadowOpacity || picture[p - Canvas * 4] <= ShadowOpacity || picture[p + Canvas * 4] <= ShadowOpacity);
                    if (isRim) trimmed[to + i - 3] = 0;
                }
            }
            return trimmed;
        }

        /// <summary>From the front to the back: whatever rises above the ground in front of it is visible.</summary>
        private void DrawColumn(byte[] picture, int x, float[] shade)
        {
            int visible = Window;
            float heightBefore = 0;
            for (int y = Window - 3; y >= 2; y--)
            {
                int i = y * Window + x;
                float height = _heights[i];
                int top = y - (int)height;
                if (height <= 0)
                {
                    if (y < visible && shade[y] > 1) Put(picture, x, y, 0, 0, ShadowOpacity);
                    visible = Math.Min(visible, y);
                    heightBefore = 0;
                    continue;
                }
                if (top >= visible)
                {
                    heightBefore = height;
                    continue;
                }

                float light = GetLight(i, shade[y] > height + 3);
                // Behind an edge a part of the mountain is hidden. A dark line separates both.
                bool isEdge = visible < y - heightBefore - 3;
                for (int screen = Math.Min(visible - 1, y); screen >= top; screen--)
                {
                    int above = y - screen;
                    // Layers of rock that are slightly tilted
                    float layer = Smooth((_left + x) / 22f, (above + 0.3f * (_left + x)) / 4f, 9) - 0.5f;
                    float tone = light + 0.2f * layer;
                    // The foot lies in the shade of the land around it.
                    if (above < 7) tone -= 0.05f * (7 - above) / 2;
                    int level = Math.Clamp((int)(tone * Tones), 1, Tones - 1);
                    if (isEdge && screen == Math.Min(visible - 1, y)) level = 1;
                    Put(picture, x, screen, level, above, (byte)(255 - OpacityPerTile * ((_top + y) / TileSize - (_top + screen) / TileSize)));
                }
                visible = top;
                heightBefore = height;
            }
        }

        private float GetLight(int i, bool isShaded)
        {
            const int wide = 5;
            (float broadEast, float broadSouth) = GetSlope(i, wide);
            float length = MathF.Sqrt(broadEast * broadEast + broadSouth * broadSouth + 1);
            // Bright from the left, so that every ridge has a light and a dark side
            float light = 0.5f + (0.33f * broadEast - 0.12f * broadSouth + 0.1f) / length;
            // Crags stand out on both sides.
            (float east, float south) = GetSlope(i, 1);
            light += Math.Clamp(0.17f * (east - broadEast) - 0.05f * (south - broadSouth), -0.3f, 0.3f);
            return isShaded ? light * 0.72f : light;
        }

        private (float East, float South) GetSlope(int i, int reach)
        {
            int left = Math.Max(i - reach, 0), right = Math.Min(i + reach, _heights.Length - 1), up = Math.Max(i - reach * Window, 0), down = Math.Min(i + reach * Window, _heights.Length - 1);
            return ((_heights[right] - _heights[left]) / (2 * reach), (_heights[down] - _heights[up]) / (2 * reach));
        }

        private void Put(byte[] picture, int x, int y, int level, int height, byte opacity)
        {
            if (y is < Margin - 1 or > Margin + ChunkSize) return;
            int i = ((y - Margin + 1) * Canvas + x - Margin + 1) * 4;
            picture[i] = (byte)(level * 32);
            picture[i + 1] = (byte)Math.Clamp(height, 0, 255);
            picture[i + 2] = (byte)(255 * (0.85f * Smooth((_left + x) / 7f, (_top + y) / 5f, 11) + 0.15f * Hash(_left + x, _top + y, 12)));
            picture[i + 3] = opacity;
        }

        private float Hash(int x, int y, int layer)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + (_map.Seed * 31 + layer) * 1274126177);
                h = (h ^ (h >> 13)) * 1274126177;
                return ((h ^ (h >> 16)) & 0xffff) / 65536f;
            }
        }

        private float Smooth(float x, float y, int layer)
        {
            int cellX = Mathf.FloorToInt(x), cellY = Mathf.FloorToInt(y);
            float partX = x - cellX, partY = y - cellY;
            partX *= partX * (3 - 2 * partX);
            partY *= partY * (3 - 2 * partY);
            float top = Mathf.Lerp(Hash(cellX, cellY, layer), Hash(cellX + 1, cellY, layer), partX);
            float bottom = Mathf.Lerp(Hash(cellX, cellY + 1, layer), Hash(cellX + 1, cellY + 1, layer), partX);
            return Mathf.Lerp(top, bottom, partY);
        }
    }
}
