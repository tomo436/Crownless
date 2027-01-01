using System.Collections.Generic;
using System.Linq;
using Crownless.Simulation;
using Crownless.Simulation.Combat;
using Crownless.Simulation.World;
using Godot;

namespace Crownless;

/// <summary>Arrows in flight. They only show what has already been decided.</summary>
public partial class ArrowLayer : Node2D
{
    private const double FlightSeconds = 0.22;
    private const float Length = 7f;
    private const float ShoulderHeight = 7f;
    private const float TowerHeight = 26f;

    private static readonly Color Shaft = Color.FromHtml("4a3324");

    private readonly List<(Vector2 From, Vector2 To, double Age)> _arrows = [];

    /// <summary>Some arrow is in the air.</summary>
    public bool IsFlying => _arrows.Count > 0;

    public override void _Ready() => ZIndex = 1;

    /// <param name="blows">Those from close by are left out.</param>
    public void Add(GameState game, IReadOnlyList<Blow> blows)
    {
        foreach (Blow blow in blows.Where(b => b.IsArrow))
        {
            bool isTower = game.Map.FindStructureAt(blow.From) is not null;
            Vector2 from = WorldView.ToPixel(blow.From) + (isTower ? new Vector2(WorldView.TileSize / 2f, WorldView.TileSize * 1.5f - TowerHeight) : new Vector2(0, -ShoulderHeight));
            _arrows.Add((from, WorldView.ToPixel(blow.To) + new Vector2(0, -ShoulderHeight), 0));
        }
        if (blows.Count > 0) QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (_arrows.Count == 0 || WorldTime.Delta <= 0) return;
        for (int i = 0; i < _arrows.Count; i++) _arrows[i] = _arrows[i] with { Age = _arrows[i].Age + WorldTime.Delta };
        _arrows.RemoveAll(a => a.Age >= FlightSeconds);
        QueueRedraw();
    }

    public override void _Draw()
    {
        foreach ((Vector2 from, Vector2 to, double age) in _arrows)
        {
            Vector2 tip = from.Lerp(to, (float)(age / FlightSeconds));
            DrawLine(tip, tip - (to - from).Normalized() * Length, Shaft, 1.5f);
        }
    }
}
