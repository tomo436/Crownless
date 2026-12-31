namespace Crownless.Simulation;

/// <summary>Figures for the summary at the end of a game.</summary>
public sealed class Chronicle
{
    public int MostResidents { get; internal set; }
    public int Recruited { get; internal set; }
    public int Deaths { get; internal set; }
}
