using Crownless.Simulation.Combat;
using Crownless.Simulation.Economy;
using Crownless.Simulation.People;
using Crownless.Simulation.World;

namespace Crownless.Simulation;

public enum PlacementResult
{
    Ok,
    /// <summary>Water, trees, buildings or fields are in the way.</summary>
    Blocked,
    /// <summary>This building or another one would no longer be reachable.</summary>
    Unreachable,
    NotEnoughWood,
    NotEnoughStone,
    /// <summary>Nothing grows on mountain scree.</summary>
    Infertile,
    /// <summary>Quarry and mine need a deposit nearby.</summary>
    NoDeposit,
    /// <summary>There is a neighbouring village here.</summary>
    ForeignLand,
}

/// <summary>Rules for building and demolishing.</summary>
internal static class Construction
{
    private const int DetourRange = 6;

    public static PlacementResult Check(GameState game, StructureKind kind, TilePos position)
    {
        var structure = new Structure(0, kind, position, isBuilt: false);
        if (game.Neighbors.Any(n => structure.Tiles.Concat(structure.FieldTiles).Any(n.Contains))
            || game.Settlers.Any(s => structure.Tiles.Concat(structure.FieldTiles).Any(s.Contains))) return PlacementResult.ForeignLand;
        if (structure.FieldTiles.Any(t => game.Map.Contains(t) && game.Map.GetBiome(t) == Biome.Mountains)) return PlacementResult.Infertile;
        if (!structure.Info.CanBuild || !game.Map.CanPlace(structure)) return PlacementResult.Blocked;
        // Nobody builds in the middle of the bandit camp.
        if (game.Camp is { } camp && structure.Tiles.Concat(structure.FieldTiles).Any(t => camp.DistanceTo(t) <= BanditBehavior.Clearing)) return PlacementResult.Blocked;
        if (structure.Info.Mines != Deposit.None && !FindDeposits(game, structure).Any()) return PlacementResult.NoDeposit;
        if (!StaysConnected(game, structure)) return PlacementResult.Unreachable;
        if (game.Stock[Resource.Wood] < structure.Info.WoodCost) return PlacementResult.NotEnoughWood;
        return game.Stock[Resource.Stone] < structure.Info.StoneCost ? PlacementResult.NotEnoughStone : PlacementResult.Ok;
    }

    public static PlacementResult TryBuild(GameState game, StructureKind kind, TilePos position)
    {
        PlacementResult result = Check(game, kind, position);
        if (result != PlacementResult.Ok) return result;

        game.Stock[Resource.Wood] -= StructureInfo.Get(kind).WoodCost;
        game.Stock[Resource.Stone] -= StructureInfo.Get(kind).StoneCost;
        var site = new Structure(game.NextStructureId++, kind, position, isBuilt: false);
        game.Map.AddStructure(site);
        ClearPeople(game, site);
        return result;
    }

    public static bool CanDemolish(GameState game, Structure structure) =>
        // Nobody carries beams out of a burning house.
        structure.Info.CanBuild && !structure.IsBurning
        && (structure.Kind != StructureKind.Storage
            || !structure.IsBuilt
            || game.Map.Structures.Count(s => s.Kind == StructureKind.Storage && s.IsBuilt) > 1);

    /// <summary>Suitable deposits within range of a quarry or mine.</summary>
    public static IEnumerable<TilePos> FindDeposits(GameState game, Structure workplace)
    {
        const int Range = StructureInfo.MiningRange;
        for (int y = workplace.Position.Y - Range; y < workplace.Position.Y + Structure.Size + Range; y++)
        {
            for (int x = workplace.Position.X - Range; x < workplace.Position.X + Structure.Size + Range; x++)
            {
                var tile = new TilePos(x, y);
                if (game.Map.Contains(tile) && workplace.Info.CanMine(game.Map.GetDeposit(tile)) && game.IsOnMainland(tile)) yield return tile;
            }
        }
    }

    /// <summary>Construction sites refund everything, finished buildings half.</summary>
    public static (int Wood, int Stone) GetRefund(Structure structure)
    {
        int divisor = structure.IsBuilt ? 2 : 1;
        return (structure.Info.WoodCost / divisor, structure.Info.StoneCost / divisor);
    }

    public static bool TryDemolish(GameState game, Structure structure)
    {
        if (!CanDemolish(game, structure)) return false;

        (int wood, int stone) = GetRefund(structure);
        game.Stock[Resource.Wood] += wood;
        game.Stock[Resource.Stone] += stone;
        Remove(game, structure);
        return true;
    }

    /// <summary>The building is gone, whether demolished or burned down.</summary>
    public static void Remove(GameState game, Structure structure)
    {
        game.Map.RemoveStructure(structure);
        foreach (Resident resident in game.Residents.Where(r => r.EmployerId == structure.Id).ToList())
        {
            Barracks.Discharge(game, resident);
            resident.EmployerId = null;
        }
    }

    /// <summary>Afterwards nobody stands inside the building and no path in progress leads through it.</summary>
    private static void ClearPeople(GameState game, Structure site)
    {
        HashSet<TilePos> tiles = site.Tiles.ToHashSet();
        bool[] reached = FindReachable(game.Map);
        TilePos door = site.AccessTiles.First(t => IsReached(game.Map, reached, t));
        foreach (Resident resident in game.People)
        {
            bool isInside = tiles.Contains(resident.Tile);
            if (!isInside && !resident.Path.Any(tiles.Contains)) continue;
            ResidentBehavior.Stop(resident);
            if (isInside) resident.Tile = door;
        }
        foreach (Creature animal in game.Enemies)
        {
            bool isInside = tiles.Contains(animal.Tile);
            if (!isInside && !animal.Path.Any(tiles.Contains)) continue;
            animal.Halt();
            if (isInside) animal.Tile = door;
        }
    }

    // Place it tentatively and check that all doors, residents, forest and deposits are still reachable.
    private static bool StaysConnected(GameState game, Structure added)
    {
        WorldMap map = game.Map;
        map.SetOccupied(added, true);
        try
        {
            if (LeavesWaysOpen(game, added)) return true;
            bool[] reached = FindReachable(map);
            return map.Structures.Append(added).All(s => s.AccessTiles.Any(t => IsReached(map, reached, t)))
                && game.People.All(r => !map.IsWalkable(r.Tile) || IsReached(map, reached, r.Tile))
                && !CutsOffNature(game, reached);
        }
        finally
        {
            map.SetOccupied(added, false);
        }
    }

    /// <summary>
    /// Quick check of the neighbourhood: if you can walk around the building, it cuts nothing off.
    /// Only if that is unclear does the whole map have to be searched.
    /// </summary>
    private static bool LeavesWaysOpen(GameState game, Structure added)
    {
        WorldMap map = game.Map;
        List<TilePos> sides = added.SurroundingTiles.Where(map.IsWalkable).ToList();
        if (!added.AccessTiles.Any(map.IsWalkable) || !game.IsOnMainland(sides[0])) return false;
        if (map.Structures.Any(s => s.DistanceTo(added.Position) <= DetourRange && !s.AccessTiles.Any(map.IsWalkable))) return false;

        var seen = new HashSet<TilePos> { sides[0] };
        var open = new Stack<TilePos>(seen);
        while (open.TryPop(out TilePos tile))
        {
            foreach (TilePos next in new TilePos[] { new(tile.X + 1, tile.Y), new(tile.X - 1, tile.Y), new(tile.X, tile.Y + 1), new(tile.X, tile.Y - 1) })
            {
                if (added.DistanceTo(next) <= DetourRange && map.IsWalkable(next) && seen.Add(next)) open.Push(next);
            }
        }
        return sides.All(seen.Contains);
    }

    // Otherwise woodcutters would head for the same unreachable tree again and again.
    private static bool CutsOffNature(GameState game, bool[] reached)
    {
        for (int i = 0; i < reached.Length; i++)
        {
            if (reached[i]) continue;
            var tile = new TilePos(i % game.Map.Width, i / game.Map.Width);
            bool isForest = game.Map.HasTree(tile.X, tile.Y) || game.Map.GetTerrain(tile.X, tile.Y) == Terrain.ForestFloor;
            if ((isForest || game.Map.GetDeposit(tile) != Deposit.None) && game.Map.IsWalkable(tile) && game.IsOnMainland(tile)
                // Corners between foreign houses are not the player's fault.
                && !game.Neighbors.Any(n => n.Contains(tile))) return true;
        }
        return false;
    }

    private static bool[] FindReachable(WorldMap map)
    {
        Structure? fire = map.Structures.FirstOrDefault(s => s.Kind == StructureKind.Campfire);
        TilePos center = fire is null ? map.Start : fire.AccessTiles.FirstOrDefault(map.IsWalkable, map.Start);
        return map.FindConnected(center, map.IsWalkable);
    }

    private static bool IsReached(WorldMap map, bool[] reached, TilePos tile) =>
        map.Contains(tile) && reached[tile.Y * map.Width + tile.X];
}
