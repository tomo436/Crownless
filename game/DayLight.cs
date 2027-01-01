using System;
using Crownless.Simulation.Time;
using Godot;

namespace Crownless;

/// <summary>Colours the world in the course of a day: a golden evening, a short blue night and a fresh morning.</summary>
public partial class DayLight : CanvasModulate
{
    private static readonly Color Evening = new(1f, 0.84f, 0.68f), Night = new(0.5f, 0.56f, 0.85f);

    /// <summary>At high speed a day takes only seconds, so nights stay pale then instead of flickering.</summary>
    private const float SpeedyStrength = 0.45f;

    private float _strength = 1, _usualStrength = 1;

    /// <summary>How dark it is, from 0 to 1. For everything that shines.</summary>
    public static float Darkness { get; private set; }

    public void Show(GameDate date, float tickFraction, GameSpeed speed, double delta)
    {
        // A pause changes nothing about the light.
        if (speed != GameSpeed.Paused) _usualStrength = speed == GameSpeed.VeryFast ? SpeedyStrength : 1;
        _strength = Mathf.MoveToward(_strength, Settings.HasNights ? _usualStrength : 0, (float)delta);
        float time = (date.Tick % GameDate.TicksPerDay + tickFraction) / GameDate.TicksPerDay;
        float evening = Mathf.SmoothStep(0.62f, 0.74f, time) * (1 - Mathf.SmoothStep(0.76f, 0.84f, time));
        float night = Mathf.SmoothStep(0.74f, 0.84f, time) * (1 - Mathf.SmoothStep(0.94f, 1f, time));
        Darkness = MathF.Max(night, evening * 0.45f) * _strength;
        Color = Colors.White.Lerp(Evening, evening * _strength).Lerp(Night, night * _strength);
    }
}
