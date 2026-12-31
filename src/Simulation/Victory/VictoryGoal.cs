namespace Crownless.Simulation.Victory;

/// <summary>What you can achieve in a game. You may keep playing after each of them.</summary>
// The order is stored in save games. Add new goals only at the end.
public enum VictoryGoal : byte
{
    /// <summary>Your village is the free capital of several vassals.</summary>
    Kingdom,
    /// <summary>No other village has been as wealthy as yours for years.</summary>
    RichestTown,
    /// <summary>No foreign kingdom is left, and every village is loyal to you or allied with you.</summary>
    UnitedRealm,
}

/// <summary>A goal you have reached, and when.</summary>
public sealed record Triumph(VictoryGoal Goal, long Tick);

/// <summary>How far you are from each goal.</summary>
/// <param name="Vassals">Number of your vassals.</param>
/// <param name="IsFree">Whether you have no lord.</param>
/// <param name="Wealth">Value of your goods and gold.</param>
/// <param name="Rival">The wealthiest other village, or null if all are abandoned.</param>
/// <param name="RichYears">New years in a row on which you were the wealthiest.</param>
/// <param name="Bound">Inhabited villages that are your vassals or allies and belong to no kingdom.</param>
/// <param name="Villages">All inhabited villages.</param>
/// <param name="Kingdoms">Foreign kingdoms.</param>
public sealed record VictoryProgress(int Vassals, bool IsFree, int Wealth, string? Rival, int RivalWealth, int RichYears, int Bound, int Villages, int Kingdoms);
