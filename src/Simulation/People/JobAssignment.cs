using Crownless.Simulation.World;

namespace Crownless.Simulation.People;

/// <summary>
/// Assigns residents to jobs. The player's priority counts first, then every building gets
/// one worker before any gets a second. Buildings without work are skipped.
/// </summary>
internal static class JobAssignment
{
    // Order for equal priority.
    private static readonly StructureKind[] Importance =
    [
        StructureKind.Farmhouse,
        StructureKind.Bakery,
        StructureKind.Workshop,
        StructureKind.Woodcutter,
        StructureKind.HunterLodge,
        StructureKind.CharcoalKiln,
        StructureKind.Quarry,
        StructureKind.Mine,
        StructureKind.Smithy,
    ];

    public static void Update(GameState game)
    {
        List<Resident> workers = game.Residents.Where(r => r is { IsLeader: false, IsWounded: false, SquadId: 0, CaravanId: 0, CampaignId: 0, Soldier: Combat.SoldierKind.None, IsLevy: false }).ToList();
        List<Structure> posts = game.Map.Structures
            .Where(s => s.IsBuilt && s.Info.WorkSlots > 0 && s.Priority != WorkPriority.Off && Work.HasWork(game, s))
            .SelectMany(s => Enumerable.Range(0, s.Info.WorkSlots).Select(slot => (Structure: s, Slot: slot)))
            .OrderByDescending(p => p.Structure.Priority)
            .ThenBy(p => p.Slot)
            .ThenBy(p => Array.IndexOf(Importance, p.Structure.Kind))
            .ThenBy(p => p.Structure.Id)
            .Select(p => p.Structure)
            .Take(workers.Count)
            .ToList();

        // Anyone already working in one of these places keeps it.
        foreach (Resident worker in workers)
        {
            int index = posts.FindIndex(p => p.Id == worker.EmployerId);
            if (index >= 0) posts.RemoveAt(index);
            else worker.EmployerId = null;
        }

        foreach (Structure post in posts)
        {
            Resident? nearest = workers
                .Where(w => w.EmployerId is null)
                .OrderBy(w => post.DistanceTo(w.Tile))
                .ThenBy(w => w.Id)
                .FirstOrDefault();
            if (nearest is not null) nearest.EmployerId = post.Id;
        }
    }
}
