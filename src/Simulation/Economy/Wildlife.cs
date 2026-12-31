using Crownless.Simulation.World;

namespace Crownless.Simulation.Economy;

/// <summary>
/// Game lives in areas of 32 by 32 tiles, plenty in the forest and little on open land. It grows back slowly,
/// so hunting feeds only a limited number of people.
/// </summary>
public sealed class Wildlife
{
    public const int RegionSize = 32;

    /// <summary>An area hunted empty has recovered after this many days.</summary>
    public const int DaysToRecover = 20;

    private const float TilesPerAnimal = 32;
    private const float OpenLandFactor = 0.25f;

    private readonly WorldMap _map;
    private readonly int _columns;

    internal Wildlife(WorldMap map)
    {
        _map = map;
        _columns = (map.Width + RegionSize - 1) / RegionSize;
        Shares = new float[_columns * ((map.Height + RegionSize - 1) / RegionSize)];
        Array.Fill(Shares, 1f);
    }

    /// <summary>How much of the possible population lives in each area, from 0 to 1.</summary>
    internal float[] Shares { get; }

    internal int RegionOf(TilePos tile) => tile.Y / RegionSize * _columns + tile.X / RegionSize;

    /// <summary>Areas a hunter reaches within this radius.</summary>
    internal IEnumerable<int> RegionsAround(TilePos center, int range)
    {
        int left = Math.Max(0, center.X - range) / RegionSize, right = Math.Min(_map.Width - 1, center.X + range) / RegionSize;
        int top = Math.Max(0, center.Y - range) / RegionSize, bottom = Math.Min(_map.Height - 1, center.Y + range) / RegionSize;
        for (int y = top; y <= bottom; y++)
        {
            for (int x = left; x <= right; x++) yield return y * _columns + x;
        }
    }

    internal float CountAnimals(int region) => Shares[region] * GetCapacity(region);

    /// <summary>Most animals the area can feed. Fields and roads do not count.</summary>
    internal float GetCapacity(int region)
    {
        int left = region % _columns * RegionSize, top = region / _columns * RegionSize;
        float tiles = 0;
        for (int y = top; y < Math.Min(top + RegionSize, _map.Height); y++)
        {
            for (int x = left; x < Math.Min(left + RegionSize, _map.Width); x++)
            {
                Terrain terrain = _map.GetTerrain(x, y);
                if (terrain == Terrain.ForestFloor) tiles++;
                else if (terrain.IsFertile()) tiles += OpenLandFactor;
            }
        }
        return tiles / TilesPerAnimal;
    }

    internal bool TryTake(TilePos tile)
    {
        int region = RegionOf(tile);
        float capacity = GetCapacity(region);
        if (Shares[region] * capacity < 1) return false;
        Shares[region] -= 1 / capacity;
        return true;
    }

    internal void StartDay()
    {
        for (int i = 0; i < Shares.Length; i++) Shares[i] = Math.Min(1f, Shares[i] + 1f / DaysToRecover);
    }
}
