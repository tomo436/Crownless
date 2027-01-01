using System;
using System.Collections.Generic;
using System.Linq;
using Crownless.Simulation;
using Crownless.Simulation.Neighbors;
using Crownless.Simulation.World;

namespace Crownless;

/// <summary>
/// Paths trodden by many feet. They only exist in the picture and follow from the buildings alone, so a loaded game shows the same ones:
/// every building is connected with the nearest one that is closer to the fire.
/// </summary>
public static class Trails
{
    private const byte Doorstep = 235, Middle = 200, Beside = 70;

    /// <summary>Further apart nobody walks often enough.</summary>
    private const int MaxLength = 45;

    /// <returns>How trodden every tile is, row by row.</returns>
    public static byte[] Draw(GameState game)
    {
        var worn = new byte[game.Map.Width * game.Map.Height];
        List<Structure> buildings = game.Map.Structures.Where(s => s is { IsBuilt: true, Kind: not StructureKind.Wall }).ToList();
        if (buildings.Find(b => b.Kind == StructureKind.Campfire) is { } fire) Connect(game.Map, worn, fire.Position, buildings.Where(b => b != fire).Select(b => b.Position));
        foreach (Neighbor village in game.Neighbors.Where(n => !n.IsAbandoned)) Connect(game.Map, worn, village.Center, village.Houses.Take(village.InhabitedHouses));
        return worn;
    }

    private static void Connect(WorldMap map, byte[] worn, TilePos center, IEnumerable<TilePos> corners)
    {
        var connected = new List<TilePos> { Door(center) };
        foreach (TilePos door in corners.Select(Door).OrderBy(d => Distance(d, connected[0])))
        {
            TilePos goal = connected.MinBy(c => Distance(c, door));
            for (int x = -1; x <= 0; x++) Wear(map, worn, door.X + x, door.Y, Doorstep);
            if (Distance(goal, door) <= MaxLength) Walk(map, worn, door, goal);
            connected.Add(door);
        }
    }

    /// <summary>In front of the middle of a building.</summary>
    private static TilePos Door(TilePos corner) => new(corner.X + Structure.Size / 2, corner.Y + Structure.Size);

    private static int Distance(TilePos a, TilePos b) => Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y);

    private static void Walk(WorldMap map, byte[] worn, TilePos from, TilePos to)
    {
        int steps = Math.Max(Math.Abs(to.X - from.X), Math.Abs(to.Y - from.Y));
        for (int i = 0; i <= steps; i++)
        {
            float part = steps == 0 ? 0 : i / (float)steps;
            // A slight bend looks trodden, a ruler does not.
            float bend = MathF.Sin(part * MathF.PI) * steps * 0.08f * ((from.X + from.Y) % 2 == 0 ? 1 : -1);
            bool isWide = Math.Abs(to.X - from.X) > Math.Abs(to.Y - from.Y);
            int x = (int)MathF.Round(from.X + (to.X - from.X) * part + (isWide ? 0 : bend)), y = (int)MathF.Round(from.Y + (to.Y - from.Y) * part + (isWide ? bend : 0));
            Wear(map, worn, x, y, Middle);
            Wear(map, worn, x + (isWide ? 0 : 1), y + (isWide ? 1 : 0), Beside);
        }
    }

    private static void Wear(WorldMap map, byte[] worn, int x, int y, byte amount)
    {
        if (!map.Contains(x, y)) return;
        int index = y * map.Width + x;
        worn[index] = Math.Max(worn[index], amount);
    }
}
