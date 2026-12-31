using System;
using Crownless.Simulation.Time;
using Godot;

namespace Crownless;

/// <summary>Shows tiles in the colours of the current season.</summary>
public sealed class SeasonMaterial
{
    /// <summary>Share of the season in which the landscape changes, i.e. the first two days.</summary>
    private const float TransitionLength = 0.2f;

    private readonly Texture2D[] _seasons;
    private Season? _shown;

    /// <param name="seasons">One texture per season, all with the same layout.</param>
    public SeasonMaterial(Texture2D[] seasons)
    {
        _seasons = seasons;
        Material = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/season.gdshader") };
    }

    public ShaderMaterial Material { get; }

    public void Show(GameDate date)
    {
        if (_shown != date.Season)
        {
            _shown = date.Season;
            int previous = ((int)date.Season + GameDate.SeasonsPerYear - 1) % GameDate.SeasonsPerYear;
            Material.SetShaderParameter("from_season", _seasons[previous]);
            Material.SetShaderParameter("to_season", _seasons[(int)date.Season]);
        }

        // The game starts in the middle of spring, not with melting snow.
        bool isFirstSeason = date.Tick < GameDate.TicksPerSeason;
        Material.SetShaderParameter("blend", isFirstSeason ? 1f : Math.Min(1f, date.SeasonProgress / TransitionLength));
    }
}
