namespace Crownless.Simulation.World;

/// <summary>Generates an island with its biomes and forest.</summary>
public static class WorldGenerator
{
    public const int DefaultSize = 512;

    /// <summary>Half the width and height of the free starting area, not counting the centre.</summary>
    public const int StartHalfWidth = 10;
    public const int StartHalfHeight = 6;

    private const int MinSize = 64;
    private const int ClearingFringe = 8;

    private const float DeepWaterLevel = 0.30f;
    private const float WaterLevel = 0.37f;
    private const float SandLevel = 0.40f;

    /// <summary>From this share of the way from the centre to the edge another biome begins on average.</summary>
    private const float BiomeBorder = 0.42f;

    /// <summary>How strongly the borders of the biomes meander.</summary>
    private const float BorderWaviness = 0.4f;
    private const float BorderFringe = 0.02f;

    /// <summary>On smaller maps there is no room for other biomes around the village.</summary>
    private const int MinSizeForBiomes = 256;

    /// <param name="home">Biome the village starts in.</param>
    public static WorldMap Generate(int seed, int width = DefaultSize, int height = DefaultSize, Biome home = Biome.Grassland)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, MinSize);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, MinSize);

        var map = new WorldMap(width, height, seed);
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                map.SetBiome(new TilePos(x, y), PickBiome(map, x, y));
                map.SetTerrain(x, y, PickTerrain(map, x, y));
            }
        }
        var canRise = new bool[width * height];
        for (int i = 0; i < canRise.Length; i++) canRise[i] = map.GetBiome(new TilePos(i % width, i / width)) == Biome.Mountains && map.GetTerrain(i % width, i / width).IsFertile();
        bool[] isRock = MountainRanges.Find(map, canRise);
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                if (isRock[y * width + x]) map.SetTerrain(x, y, Terrain.Cliff);
                (Biome biome, Terrain terrain) = (map.GetBiome(new TilePos(x, y)), map.GetTerrain(x, y));
                map.SetTree(x, y, Noise.Hash(x, y, unchecked(seed + 77)) < TreeDensity(biome, terrain));
            }
        }

        map.Start = FindStart(map, home);
        ClearStart(map, home);
        DepositPlacer.Place(map);
        return map;
    }

    /// <summary>Snow lies in the north, desert in the south and mountains in the east or west depending on the world. Grassland is in the middle.</summary>
    private static Biome PickBiome(WorldMap map, int x, int y)
    {
        if (Math.Min(map.Width, map.Height) < MinSizeForBiomes) return Biome.Grassland;

        float east = 2f * x / (map.Width - 1) - 1f, south = 2f * y / (map.Height - 1) - 1f;
        if ((map.Seed & 1) == 0) east = -east;
        float fringe = (Noise.Hash(x, y, unchecked(map.Seed + 1201)) - 0.5f) * BorderFringe;
        south += (Noise.Fractal(x / 60f, y / 60f, unchecked(map.Seed + 70001), 3) - 0.5f) * BorderWaviness + fringe;
        east += (Noise.Fractal(x / 60f, y / 60f, unchecked(map.Seed + 80021), 3) - 0.5f) * BorderWaviness + fringe;
        if (south < -BiomeBorder) return Biome.Snow;
        if (south > BiomeBorder) return Biome.Desert;
        return east > BiomeBorder ? Biome.Mountains : Biome.Grassland;
    }

    private static Terrain PickTerrain(WorldMap map, int x, int y)
    {
        float elevation = Noise.Fractal(x / 48f, y / 48f, map.Seed, 5) - EdgeFalloff(map, x, y);
        if (elevation < DeepWaterLevel) return Terrain.DeepWater;
        if (elevation < WaterLevel) return Terrain.ShallowWater;
        if (elevation < SandLevel) return Terrain.Sand;

        float moisture = Noise.Fractal(x / 26f, y / 26f, unchecked(map.Seed + 50021), 4);
        return moisture > ForestMoisture(map.GetBiome(new TilePos(x, y))) ? Terrain.ForestFloor : Terrain.Grass;
    }

    /// <summary>Lowers the land towards the edge of the map so that the world is surrounded by sea.</summary>
    private static float EdgeFalloff(WorldMap map, int x, int y)
    {
        float dx = MathF.Abs(2f * x / (map.Width - 1) - 1f);
        float dy = MathF.Abs(2f * y / (map.Height - 1) - 1f);
        float t = Math.Clamp((MathF.Max(dx, dy) - 0.78f) / 0.22f, 0f, 1f);
        return t * t;
    }

    /// <summary>The higher, the less forest. In the desert only small oases remain.</summary>
    private static float ForestMoisture(Biome biome) => biome switch
    {
        Biome.Mountains => 0.58f,
        Biome.Snow => 0.56f,
        Biome.Desert => 0.66f,
        _ => 0.53f,
    };

    private static float TreeDensity(Biome biome, Terrain terrain) => (biome, terrain) switch
    {
        (Biome.Grassland, Terrain.ForestFloor) => 0.55f,
        (Biome.Grassland, Terrain.Grass) => 0.025f,
        (Biome.Desert, Terrain.ForestFloor) => 0.3f,
        (Biome.Desert, Terrain.Grass) => 0.008f,
        (_, Terrain.ForestFloor) => 0.45f,
        (_, Terrain.Grass) => 0.015f,
        _ => 0f,
    };

    /// <summary>Finds the place on solid ground closest to the centre of the map.</summary>
    private static TilePos FindStart(WorldMap map, Biome home)
    {
        int centerX = map.Width / 2, centerY = map.Height / 2;
        var best = new TilePos(centerX, centerY);
        int bestDistance = int.MaxValue;

        for (int y = StartHalfHeight; y < map.Height - StartHalfHeight; y++)
        {
            for (int x = StartHalfWidth; x < map.Width - StartHalfWidth; x++)
            {
                int distance = (x - centerX) * (x - centerX) + (y - centerY) * (y - centerY);
                if (distance < bestDistance && IsFertileArea(map, x, y, home))
                {
                    best = new TilePos(x, y);
                    bestDistance = distance;
                }
            }
        }
        return best;
    }

    private static bool IsFertileArea(WorldMap map, int centerX, int centerY, Biome home)
    {
        for (int y = centerY - StartHalfHeight; y <= centerY + StartHalfHeight; y++)
        {
            for (int x = centerX - StartHalfWidth; x <= centerX + StartHalfWidth; x++)
            {
                if (!map.GetTerrain(x, y).IsFertile() || map.GetBiome(new TilePos(x, y)) != home) return false;
            }
        }
        return true;
    }

    /// <summary>
    /// Turns the starting area into free land, even if the world had no suitable place.
    /// The forest around it is thinned irregularly so that no rectangle is visible.
    /// </summary>
    private static void ClearStart(WorldMap map, Biome home)
    {
        int reachX = StartHalfWidth + ClearingFringe, reachY = StartHalfHeight + ClearingFringe;
        for (int y = map.Start.Y - reachY; y <= map.Start.Y + reachY; y++)
        {
            for (int x = map.Start.X - reachX; x <= map.Start.X + reachX; x++)
            {
                if (!map.Contains(x, y)) continue;

                int outsideX = Math.Max(0, Math.Abs(x - map.Start.X) - StartHalfWidth);
                int outsideY = Math.Max(0, Math.Abs(y - map.Start.Y) - StartHalfHeight);
                bool isCore = outsideX == 0 && outsideY == 0;
                if (!isCore)
                {
                    float distance = MathF.Sqrt(outsideX * outsideX + outsideY * outsideY);
                    float reach = ClearingFringe * Noise.Fractal(x / 4f, y / 4f, unchecked(map.Seed + 311), 2);
                    if (distance > reach || !map.GetTerrain(x, y).IsFertile()) continue;
                }

                if (isCore) map.SetBiome(new TilePos(x, y), home);
                map.SetTerrain(x, y, Terrain.Grass);
                map.SetTree(x, y, false);
            }
        }
    }
}
