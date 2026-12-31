namespace Crownless.Simulation;

/// <summary>A leader of the village and when they took over.</summary>
/// <param name="IsFamily">Whether they belonged to the family of their predecessor.</param>
public sealed record Reign(string Name, bool IsFemale, long StartTick, bool IsFamily);

/// <summary>Figures for the summary at the end of a game.</summary>
public sealed class Chronicle
{
    private readonly List<Reign> _reigns = [];

    public int MostResidents { get; internal set; }
    public int Recruited { get; internal set; }
    public int Deaths { get; internal set; }
    public int Births { get; internal set; }

    /// <summary>All leaders in order, the current one last.</summary>
    public IReadOnlyList<Reign> Reigns => _reigns;

    internal void Add(Reign reign) => _reigns.Add(reign);
}
