using System;
using Crownless.Simulation.Time;
using Godot;

namespace Crownless;

/// <summary>Shows pictures in the colours of the current season.</summary>
public sealed class SeasonMaterial
{
    /// <summary>Share of the season in which the landscape changes, i.e. the first two days.</summary>
    private const float TransitionLength = 0.2f;

    private readonly Texture2D[] _seasons;
    private Season? _shown;

    /// <param name="shader">Path below game/world without the extension.</param>
    /// <param name="seasons">One texture per season, all with the same layout.</param>
    public SeasonMaterial(string shader, Texture2D[] seasons)
    {
        _seasons = seasons;
        Material = new ShaderMaterial { Shader = GD.Load<Shader>($"res://game/world/{shader}.gdshader") };
    }

    public ShaderMaterial Material { get; }

    public void Show(GameDate date)
    {
        if (_shown != date.Season)
        {
            _shown = date.Season;
            Material.SetShaderParameter("from_season", _seasons[(int)GetPrevious(date.Season)]);
            Material.SetShaderParameter("to_season", _seasons[(int)date.Season]);
        }
        Material.SetShaderParameter("blend", GetBlend(date));
    }

    public static Season GetPrevious(Season season) => (Season)(((int)season + GameDate.SeasonsPerYear - 1) % GameDate.SeasonsPerYear);

    /// <returns>From 0 (still looks like the previous season) to 1. The game starts in the middle of spring, not with melting snow.</returns>
    public static float GetBlend(GameDate date) => date.Tick < GameDate.TicksPerSeason ? 1f : Math.Min(1f, date.SeasonProgress / TransitionLength);
}
