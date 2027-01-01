namespace Crownless.Simulation.World;

/// <summary>
/// Places the rock faces. Every world has one long range with a few passes and some single massifs beside it.
/// Everything narrow is removed, so that mountains are always broad enough to look and act like mountains.
/// </summary>
internal static class MountainRanges
{
    /// <summary>Where the range runs, as a share of the way from the centre to the edge of the map, and how far it winds to both sides in tiles.</summary>
    private const float Course = 0.57f, Winding = 62f, MaxTilt = 0.16f;

    /// <summary>Half the width of the range in tiles.</summary>
    private const float MinHalfWidth = -3f, MaxHalfWidth = 27f;

    /// <summary>Share of the way to the northern and southern edge where the range begins to taper off, and where it ends.</summary>
    private const float TaperStart = 0.3f, TaperEnd = 0.58f;

    /// <summary>From this value of the noise a massif of its own rises.</summary>
    private const float MassifLevel = 0.69f;

    /// <summary>Nothing narrower than twice this remains, in tiles.</summary>
    private const int MinHalfThickness = 5;
    private const int MinMassif = 220;

    /// <summary>Smaller valleys without a way out are filled with rock.</summary>
    private const int MinValley = 400;

    /// <param name="canRise">Whether there may be mountains on this tile, row by row.</param>
    /// <returns>Whether a tile is rock, row by row.</returns>
    public static bool[] Find(WorldMap map, bool[] canRise)
    {
        var isRock = new bool[canRise.Length];
        for (int y = 0; y < map.Height; y++)
        {
            for (int x = 0; x < map.Width; x++) isRock[y * map.Width + x] = canRise[y * map.Width + x] && IsHigh(map, x, y);
        }
        if (!isRock.Contains(true)) return isRock;

        // Shrinking and growing again leaves only what is broad enough.
        isRock = Grow(map, Grow(map, isRock, value: false), value: true);
        RemoveSmall(map, isRock, value: true, MinMassif);
        RemoveSmall(map, isRock, value: false, MinValley);
        for (int i = 0; i < isRock.Length; i++) isRock[i] &= canRise[i];
        return isRock;
    }

    private static bool IsHigh(WorldMap map, int x, int y)
    {
        float fringe = 5f * (Noise.Fractal(x / 9f, y / 9f, unchecked(map.Seed + 90007), 2) - 0.5f);
        float south = 2f * y / (map.Height - 1) - 1f;
        float side = (map.Seed & 1) == 0 ? -1 : 1;
        float tilt = MaxTilt * (2 * Noise.Hash(1, 1, unchecked(map.Seed + 90011)) - 1);
        float center = map.Width / 2f * (1 + side * (Course + tilt * south)) + Winding * (Noise.Fractal(0.5f, y / 62f, unchecked(map.Seed + 90001), 2) - 0.5f);
        float width = MinHalfWidth + (MaxHalfWidth - MinHalfWidth) * Noise.Fractal(7.5f, y / 30f, unchecked(map.Seed + 90003), 2);
        width *= Math.Clamp((TaperEnd - MathF.Abs(south)) / (TaperEnd - TaperStart), 0f, 1f);
        if (MathF.Abs(x - center) + fringe < width) return true;
        return Noise.Fractal(x / 38f, y / 44f, unchecked(map.Seed + 90005), 2) + fringe * 0.008f > MassifLevel;
    }

    /// <summary>Spreads this value to everything within a few tiles of it.</summary>
    private static bool[] Grow(WorldMap map, bool[] tiles, bool value)
    {
        (int X, int Y)[] around = Enumerable.Range(-MinHalfThickness, 2 * MinHalfThickness + 1)
            .SelectMany(y => Enumerable.Range(-MinHalfThickness, 2 * MinHalfThickness + 1).Select(x => (x, y)))
            .Where(t => t.x * t.x + t.y * t.y <= MinHalfThickness * MinHalfThickness + 1).ToArray();
        var grown = (bool[])tiles.Clone();
        for (int y = 0; y < map.Height; y++)
        {
            for (int x = 0; x < map.Width; x++)
            {
                if (tiles[y * map.Width + x] != value || !IsBorder(map, tiles, x, y)) continue;
                foreach ((int dx, int dy) in around)
                {
                    if (map.Contains(x + dx, y + dy)) grown[(y + dy) * map.Width + x + dx] = value;
                }
            }
        }
        return grown;
    }

    private static bool IsBorder(WorldMap map, bool[] tiles, int x, int y)
    {
        bool value = tiles[y * map.Width + x];
        return Neighbors(map, x, y).Any(t => tiles[t.Y * map.Width + t.X] != value);
    }

    /// <summary>Turns connected areas of this value around if they have fewer tiles than this.</summary>
    private static void RemoveSmall(WorldMap map, bool[] tiles, bool value, int size)
    {
        var isSeen = new bool[tiles.Length];
        for (int start = 0; start < tiles.Length; start++)
        {
            if (isSeen[start] || tiles[start] != value) continue;
            isSeen[start] = true;
            var area = new List<int> { start };
            for (int i = 0; i < area.Count; i++)
            {
                foreach (TilePos tile in Neighbors(map, area[i] % map.Width, area[i] / map.Width))
                {
                    int next = tile.Y * map.Width + tile.X;
                    if (isSeen[next] || tiles[next] != value) continue;
                    isSeen[next] = true;
                    area.Add(next);
                }
            }
            if (area.Count >= size) continue;
            foreach (int tile in area) tiles[tile] = !value;
        }
    }

    private static IEnumerable<TilePos> Neighbors(WorldMap map, int x, int y)
    {
        if (x > 0) yield return new TilePos(x - 1, y);
        if (x < map.Width - 1) yield return new TilePos(x + 1, y);
        if (y > 0) yield return new TilePos(x, y - 1);
        if (y < map.Height - 1) yield return new TilePos(x, y + 1);
    }
}
