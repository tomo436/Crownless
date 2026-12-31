using Crownless.Simulation.Victory;

namespace Crownless.Simulation;

/// <summary>A leader of the village and when they took over.</summary>
/// <param name="IsFamily">Whether they belonged to the family of their predecessor.</param>
public sealed record Reign(string Name, bool IsFemale, long StartTick, bool IsFamily);

/// <summary>Figures for the summary at the end of a game.</summary>
public sealed class Chronicle
{
    private readonly List<Reign> _reigns = [];
    private readonly List<Triumph> _triumphs = [];

    public int MostResidents { get; internal set; }
    public int Recruited { get; internal set; }
    public int Deaths { get; internal set; }
    public int Births { get; internal set; }

    /// <summary>All leaders in order, the current one last.</summary>
    public IReadOnlyList<Reign> Reigns => _reigns;

    /// <summary>All goals reached so far, in order.</summary>
    public IReadOnlyList<Triumph> Triumphs => _triumphs;

    public bool HasReached(VictoryGoal goal) => _triumphs.Exists(t => t.Goal == goal);

    internal void Add(Reign reign) => _reigns.Add(reign);

    internal void Add(Triumph triumph) => _triumphs.Add(triumph);
}
