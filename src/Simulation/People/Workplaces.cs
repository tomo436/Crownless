using Crownless.Simulation.World;

namespace Crownless.Simulation.People;

/// <summary>The jobs in all finished buildings of one kind.</summary>
/// <param name="Slots">All jobs there are.</param>
/// <param name="Taken">Jobs somebody has right now.</param>
/// <param name="Idle">Open jobs nobody is needed for at the moment, for example in the fields in winter.</param>
/// <param name="Closed">Open jobs in buildings where you switched work off.</param>
public sealed record Workplaces(StructureKind Kind, int Buildings, int Slots, int Taken, int Idle, int Closed)
{
    /// <summary>Jobs that only lack a worker.</summary>
    public int Free => Slots - Taken - Idle - Closed;

    /// <summary>All jobs and how many of them are filled, without looking any closer.</summary>
    public static (int Taken, int Slots) Count(GameState game)
    {
        HashSet<int> workplaces = game.Map.Structures.Where(IsWorkplace).Select(s => s.Id).ToHashSet();
        return (game.Residents.Count(r => r.EmployerId is { } id && workplaces.Contains(id)), game.Map.Structures.Where(IsWorkplace).Sum(s => s.Info.WorkSlots));
    }

    /// <summary>One entry per kind of building, in the order of <see cref="StructureKind"/>.</summary>
    public static IReadOnlyList<Workplaces> List(GameState game) =>
        game.Map.Structures.Where(IsWorkplace).GroupBy(s => s.Kind).OrderBy(g => g.Key).Select(g => Sum(game, g.Key, g.ToList())).ToList();

    /// <summary>The building of this kind that needs a worker most, for a click on the list.</summary>
    public static Structure? FindBest(GameState game, StructureKind kind) =>
        game.Map.Structures.Where(s => s.IsBuilt && s.Kind == kind).OrderByDescending(s => s.Info.WorkSlots - CountWorkers(game, s)).ThenBy(s => s.Id).FirstOrDefault();

    private static bool IsWorkplace(Structure structure) => structure.IsBuilt && structure.Info.WorkSlots > 0;

    private static int CountWorkers(GameState game, Structure structure) => game.Residents.Count(r => r.EmployerId == structure.Id);

    private static Workplaces Sum(GameState game, StructureKind kind, List<Structure> buildings)
    {
        int slots = 0, taken = 0, idle = 0, closed = 0;
        foreach (Structure building in buildings)
        {
            int workers = CountWorkers(game, building), open = building.Info.WorkSlots - workers;
            slots += building.Info.WorkSlots;
            taken += workers;
            if (building.Priority == WorkPriority.Off) closed += open;
            else if (open > 0 && !Work.HasWork(game, building)) idle += open;
        }
        return new Workplaces(kind, buildings.Count, slots, taken, idle, closed);
    }
}
