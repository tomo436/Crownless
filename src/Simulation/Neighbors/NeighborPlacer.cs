using Crownless.Simulation.World;

namespace Crownless.Simulation.Neighbors;

/// <summary>Places the neighbouring villages at the start of a game: at least one in every biome, all far enough from the player.</summary>
internal static class NeighborPlacer
{
    private const int MinNeighbors = 5;
    private const int MaxNeighbors = 7;

    /// <summary>Smaller maps come from old save games and only have room for a few villages.</summary>
    private const int FullSize = 512;
    private const int MinSize = 256;
    private const int NeighborsOnSmallMap = 2;

    // Distances in tiles. People cover about 60 in a day.
    private const int MinDistanceToStart = 90;
    private const int MinDistanceOnSmallMap = 70;
    private const int NearestDistance = 125;
    private const int MinDistanceToEachOther = 60;
    private const int MinDistanceToStructures = 25;

    private const int Attempts = 600;
    private const int GoodPlotCount = 14;
    private const int MinPlotCount = 8;
    private const int PlotSpacing = 5;
    private const int PlotRings = 2;

    /// <summary>Residents at the start. Where little food grows, fewer people live.</summary>
    private static readonly Dictionary<Biome, (int Min, int Max)> StartResidents = new()
    {
        [Biome.Grassland] = (16, 34),
        [Biome.Mountains] = (10, 20),
        [Biome.Snow] = (12, 26),
        [Biome.Desert] = (10, 18),
    };

    private static readonly Dictionary<Biome, string[]> Names = new()
    {
        [Biome.Grassland] = ["Lindenau", "Erlenbach", "Haferfeld", "Birkenhain", "Wiesental", "Apfelrode"],
        [Biome.Mountains] = ["Hohenfels", "Grauklamm", "Erzgrund", "Steinach", "Adlerstieg", "Felsenruh"],
        [Biome.Snow] = ["Frosthagen", "Winterstein", "Weißenau", "Nebelheim", "Eisfurt", "Schneewacht"],
        [Biome.Desert] = ["Sonnenbrunn", "Goldsand", "Dürrenbach", "Salzquell", "Rotsand", "Dattelhof"],
    };

    public static void Place(GameState game)
    {
        WorldMap map = game.Map;
        int size = Math.Min(map.Width, map.Height);
        if (size < MinSize) return;

        // Separate random numbers, so that the location depends only on the world.
        var random = new GameRandom(unchecked((ulong)(uint)map.Seed * 97 + 13));
        ILookup<Biome, TilePos> tiles = (from y in Enumerable.Range(0, map.Height) from x in Enumerable.Range(0, map.Width) select new TilePos(x, y))
            .Where(game.IsOnMainland).ToLookup(map.GetBiome);

        bool isSmall = size < FullSize;
        Biome[] biomes = Enum.GetValues<Biome>();
        int count = isSmall ? NeighborsOnSmallMap : random.Next(MinNeighbors, MaxNeighbors + 1);
        var wanted = isSmall ? Enumerable.Repeat(Biome.Grassland, count).ToList() : biomes.Append(Biome.Grassland).ToList();
        while (wanted.Count < count) wanted.Add(biomes[random.Next(biomes.Length)]);

        foreach (Biome biome in wanted)
        {
            // The first village is the closest neighbour.
            int maxDistance = !isSmall && game.Neighbors.Count == 0 ? NearestDistance : int.MaxValue;
            if (FindSite(game, random, tiles[biome].ToArray(), isSmall ? MinDistanceOnSmallMap : MinDistanceToStart, maxDistance) is not { } site) continue;
            Found(game, random, biome, site.Center, site.Plots);
        }
    }

    /// <summary>A grassland name no village carries yet.</summary>
    public static string? FindFreeName(GameState game) =>
        FreeNames(game, Biome.Grassland) is { Length: > 0 } free ? free[(int)((uint)game.Map.Seed % free.Length)] : null;

    private static string[] FreeNames(GameState game, Biome biome) => Names[biome].Where(name => game.Neighbors.All(n => n.Name != name)).ToArray();

    private static (TilePos Center, List<TilePos> Plots)? FindSite(GameState game, GameRandom random, TilePos[] places, int minDistance, int maxDistance)
    {
        (TilePos Center, List<TilePos> Plots)? best = null;
        for (int i = 0; i < Attempts && places.Length > 0; i++)
        {
            TilePos center = places[random.Next(places.Length)];
            double distance = Distance(center, game.Map.Start);
            if (distance < minDistance || distance > maxDistance) continue;
            if (game.Neighbors.Any(n => Distance(n.Center, center) < MinDistanceToEachOther)) continue;
            if (game.Map.Structures.Any(s => s.DistanceTo(center) < MinDistanceToStructures)) continue;
            if (game.Camp is { } camp && camp.DistanceTo(center) < MinDistanceToStructures) continue;
            if (!Area(center, -1, 4).All(t => IsFree(game, t))) continue;

            List<TilePos> plots = FindPlots(game, random, center);
            if (plots.Count < MinPlotCount || plots.Count <= best?.Plots.Count) continue;
            best = (center, plots);
            if (plots.Count >= GoodPlotCount) break;
        }
        return best;
    }

    /// <summary>Building plots in a loose grid. At least two tiles always stay free between them.</summary>
    private static List<TilePos> FindPlots(GameState game, GameRandom random, TilePos center)
    {
        var plots = new List<TilePos>();
        for (int row = -PlotRings; row <= PlotRings; row++)
        {
            for (int column = -PlotRings; column <= PlotRings; column++)
            {
                var plot = new TilePos(center.X + column * PlotSpacing + random.Next(2), center.Y + row * PlotSpacing + random.Next(2));
                if ((row, column) != (0, 0) && Area(plot, 0, 2).All(t => IsFree(game, t))) plots.Add(plot);
            }
        }
        return plots.OrderBy(p => Distance(p, center)).ToList();
    }

    private static void Found(GameState game, GameRandom random, Biome biome, TilePos center, List<TilePos> plots)
    {
        WorldMap map = game.Map;
        foreach (TilePos tile in Area(center, -1, 4).Concat(plots.SelectMany(p => Area(p, -1, 4))))
        {
            if (!map.Contains(tile) || !map.GetTerrain(tile.X, tile.Y).IsFertile()) continue;
            map.SetTree(tile.X, tile.Y, false);
            map.SetTerrain(tile.X, tile.Y, Terrain.Grass);
        }
        foreach (TilePos tile in Streets(center).Concat(Area(center, -1, 4)))
        {
            if (!map.Contains(tile) || !map.GetTerrain(tile.X, tile.Y).IsFertile() || map.GetDeposit(tile) != Deposit.None) continue;
            map.SetTree(tile.X, tile.Y, false);
            map.SetTerrain(tile.X, tile.Y, Terrain.Path);
        }

        string[] free = FreeNames(game, biome);
        (int min, int max) = StartResidents[biome];
        int residents = random.Next(min, Math.Min(max, plots.Count * Neighbor.ResidentsPerHouse) + 1);
        var neighbor = new Neighbor
        {
            Id = game.Neighbors.Count + 1,
            Name = free[random.Next(free.Length)],
            Biome = biome,
            Center = center,
            Plots = plots,
            Residents = residents,
            ResidentsAtNewYear = residents,
            HouseCount = (residents + Neighbor.ResidentsPerHouse - 1) / Neighbor.ResidentsPerHouse,
        };
        NeighborEconomy.Stockpile(neighbor, random);
        game.AddNeighbor(neighbor);
    }

    private static IEnumerable<TilePos> Streets(TilePos center) => Enumerable.Range(-Neighbor.StreetReach, 2 * Neighbor.StreetReach + 1)
        .SelectMany(i => new TilePos[] { new(center.X + i, center.Y + Neighbor.StreetOffset), new(center.X + Neighbor.StreetOffset, center.Y + i) });

    private static bool IsFree(GameState game, TilePos tile) => game.Map.Contains(tile) && game.IsOnMainland(tile) && game.Map.IsWalkable(tile)
        && game.Map.GetTerrain(tile.X, tile.Y).IsFertile() && game.Map.GetDeposit(tile) == Deposit.None;

    /// <summary>A square whose corner is shifted by <paramref name="offset"/>.</summary>
    private static IEnumerable<TilePos> Area(TilePos corner, int offset, int size)
    {
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++) yield return new TilePos(corner.X + offset + x, corner.Y + offset + y);
        }
    }

    private static double Distance(TilePos a, TilePos b) => Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2));
}
