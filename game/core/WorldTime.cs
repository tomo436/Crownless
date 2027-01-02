using System;
using Godot;

namespace Crownless;

/// <summary>Time for everything that moves only for show, such as water, wind, smoke and animals. It stands still while the game is paused.</summary>
public static class WorldTime
{
    private const double LongestFrame = 0.1;
    private static readonly StringName Uniform = "world_time";

    /// <summary>In seconds since the game was started, without pauses.</summary>
    public static double Seconds { get; private set; }

    /// <summary>Seconds since the last picture, 0 while paused.</summary>
    public static double Delta { get; private set; }

    /// <summary>Called once per picture, before anything is drawn.</summary>
    public static void Advance(double delta, bool isPaused)
    {
        Delta = isPaused ? 0 : Math.Min(delta, LongestFrame);
        Seconds += Delta;
        RenderingServer.GlobalShaderParameterSet(Uniform, (float)Seconds);
    }
}
