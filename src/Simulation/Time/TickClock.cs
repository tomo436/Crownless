namespace Crownless.Simulation.Time;

public enum GameSpeed
{
    Paused = 0,
    Normal = 1,
    Fast = 2,
    VeryFast = 5,
}

/// <summary>
/// Translates real time into ticks. A faster game means more ticks, never bigger steps,
/// so that the world develops in the same way at any speed.
/// </summary>
public sealed class TickClock
{
    /// <summary>Longer stalls are not made up for, otherwise the game could not keep up.</summary>
    public const double MaxFrameSeconds = 0.25;

    private double _pendingTicks;

    /// <summary>Elapsed share of the next tick, for smooth movement in the presentation.</summary>
    public float TickFraction => (float)_pendingTicks;

    public GameSpeed Speed { get; set; } = GameSpeed.Normal;

    /// <returns>Number of ticks to simulate now.</returns>
    public int Advance(double elapsedSeconds)
    {
        _pendingTicks += Math.Clamp(elapsedSeconds, 0, MaxFrameSeconds) * GameDate.TicksPerSecond * (int)Speed;
        int ticks = (int)_pendingTicks;
        _pendingTicks -= ticks;
        return ticks;
    }
}
