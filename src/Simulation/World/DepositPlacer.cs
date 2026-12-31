namespace Crownless.Simulation.World;

/// <summary>Distributes rocks and ore veins in small groups. Stone and iron are guaranteed near the start.</summary>
internal static class DepositPlacer
{
    private const int MinStartDistance = 14;
    private const int NearStartDistance = 24;
    private const int AttemptsPerGroup = 12;

    /// <summary>Every biome has its own treasures. The number says how many walkable tiles there are per group.</summary>
    private static readonly (Biome Biome, Deposit Kind, int TilesPerGroup)[] Densities =
    [
        (Biome.Grassland, Deposit.Stone, 2800),
        (Biome.Grassland, Deposit.Iron, 5600),
        (Biome.Mountains, Deposit.Stone, 1400),
        (Biome.Mountains, Deposit.Iron, 1100),
        (Biome.Snow, Deposit.Stone, 8000),
        (Biome.Snow, Deposit.Iron, 8000),
        (Biome.Desert, Deposit.Stone, 8000),
        (Biome.Desert, Deposit.Gold, 3000),
    ];

    /// <summary>Trees disappear this far around, so that there is room to build next to it.</summary>
    private const int Clearing = 4;
    private const int RockRadius = 2;

    /// <summary>Free tiles a place needs at least for a group.</summary>
    private const int MinFreeTiles = 60;

    public static void Place(WorldMap map)
    {
        var random = new GameRandom(unchecked((ulong)(uint)map.Seed * 31 + 7));
        bool[] mainland = map.FindConnected(map.Start, t => !map.GetTerrain(t.X, t.Y).IsBarrier());
        foreach (Deposit kind in new[] { Deposit.Stone, Deposit.Iron }) PlaceNearStart(map, random, mainland, kind);

        ILookup<Biome, TilePos> tiles = Enumerable.Range(0, mainland.Length).Where(i => mainland[i])
            .Select(i => new TilePos(i % map.Width, i / map.Width)).ToLookup(map.GetBiome);
        foreach ((Biome biome, Deposit kind, int tilesPerGroup) in Densities)
        {
            TilePos[] places = tiles[biome].ToArray();
            int missing = places.Length / tilesPerGroup;
            for (int i = missing * AttemptsPerGroup; i > 0 && missing > 0; i--)
            {
                TilePos center = places[random.Next(places.Length)];
                if (DistanceToStart(map, center) <= NearStartDistance || !IsSuitable(map, center)) continue;
                PlaceGroup(map, random, center, kind);
                missing--;
            }
        }
    }

    private static void PlaceNearStart(WorldMap map, GameRandom random, bool[] mainland, Deposit kind)
    {
        int maxDistance = NearStartDistance;
        List<TilePos> places = [];
        // On unfavourable islands or in densely built old save games the search moves further and further out.
        while (places.Count == 0 && maxDistance < Math.Max(map.Width, map.Height))
        {
            for (int y = map.Start.Y - maxDistance; y <= map.Start.Y + maxDistance; y++)
            {
                for (int x = map.Start.X - maxDistance; x <= map.Start.X + maxDistance; x++)
                {
                    var tile = new TilePos(x, y);
                    if (!map.Contains(tile) || !mainland[y * map.Width + x] || DistanceToStart(map, tile) < MinStartDistance) continue;
                    if (IsSuitable(map, tile)) places.Add(tile);
                }
            }
            maxDistance += Clearing * 2;
        }
        if (places.Count > 0) PlaceGroup(map, random, places[random.Next(places.Count)], kind);
    }

    private static bool IsSuitable(WorldMap map, TilePos center)
    {
        int free = 0;
        foreach (TilePos tile in Around(center, Clearing))
        {
            if (!map.Contains(tile)) return false;
            if (map.GetDeposit(tile) != Deposit.None) return false;
            if (IsFree(map, tile)) free++;
        }
        return free >= MinFreeTiles && Around(center, 1).All(t => IsFree(map, t));
    }

    private static void PlaceGroup(WorldMap map, GameRandom random, TilePos center, Deposit kind)
    {
        foreach (TilePos tile in Around(center, Clearing))
        {
            // The edge of the clearing is irregular so that no rectangle is visible.
            int dx = Math.Abs(tile.X - center.X), dy = Math.Abs(tile.Y - center.Y);
            if (dx + dy <= Clearing + random.Next(3)) map.SetTree(tile.X, tile.Y, false);
        }
        foreach (TilePos tile in Around(center, RockRadius))
        {
            bool isCenter = tile == center;
            if (!IsFree(map, tile) || (!isCenter && random.Next(100) >= 40)) continue;
            map.SetTree(tile.X, tile.Y, false);
            // There is ordinary rock between ore veins too.
            map.SetDeposit(tile, !isCenter && kind != Deposit.Stone && random.Next(3) == 0 ? Deposit.Stone : kind);
        }
    }

    private static bool IsFree(WorldMap map, TilePos tile) =>
        map.IsWalkable(tile) && map.GetTerrain(tile.X, tile.Y).IsFertile();

    private static int DistanceToStart(WorldMap map, TilePos tile) =>
        Math.Max(Math.Abs(tile.X - map.Start.X), Math.Abs(tile.Y - map.Start.Y));

    private static IEnumerable<TilePos> Around(TilePos center, int radius)
    {
        for (int y = -radius; y <= radius; y++)
        {
            for (int x = -radius; x <= radius; x++) yield return new TilePos(center.X + x, center.Y + y);
        }
    }
}
