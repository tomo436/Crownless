namespace Crownless.Simulation.Time;

public enum Season
{
    Spring,
    Summer,
    Autumn,
    Winter,
}

/// <summary>A point in time in the game, counted in ticks since the start.</summary>
public readonly record struct GameDate
{
    /// <summary>Ticks per real second at normal speed.</summary>
    public const int TicksPerSecond = 10;

    // A day lasts 30 seconds, a season 5 minutes, a year 20 minutes.
    public const int TicksPerDay = 30 * TicksPerSecond;
    public const int DaysPerSeason = 10;
    public const int DaysPerYear = DaysPerSeason * SeasonsPerYear;
    public const int SeasonsPerYear = 4;
    public const int TicksPerSeason = TicksPerDay * DaysPerSeason;
    public const int TicksPerYear = TicksPerSeason * SeasonsPerYear;

    public GameDate(long tick)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(tick);
        Tick = tick;
    }

    public long Tick { get; }

    /// <summary>Starts at 1.</summary>
    public long Year => Tick / TicksPerYear + 1;

    public Season Season => (Season)(Tick % TicksPerYear / TicksPerSeason);

    /// <summary>Day within the season, starts at 1.</summary>
    public int DayOfSeason => (int)(Tick % TicksPerSeason / TicksPerDay) + 1;

    /// <summary>Remaining days until a tick, started days count in full.</summary>
    public int DaysUntil(long tick) => (int)Math.Max(0, (tick - Tick + TicksPerDay - 1) / TicksPerDay);

    /// <summary>Elapsed share of the season, from 0 up to but not including 1.</summary>
    public float SeasonProgress => Tick % TicksPerSeason / (float)TicksPerSeason;
}
