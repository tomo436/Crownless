using System;
using Crownless.Simulation.World;
using Godot;

namespace Crownless;

/// <summary>Sheep that wander around a pasture. Only for show, the shepherd shears without looking for a certain one.</summary>
public partial class Flock : Node2D
{
    private const int Sheep = 4;
    private const float Reach = 3.2f * WorldView.TileSize;
    private const float Pace = 6f;
    private const double MaxRest = 9;

    private readonly Sprite2D[] _sheep = new Sprite2D[Sheep];
    private readonly Vector2[] _goals = new Vector2[Sheep];
    private readonly double[] _rest = new double[Sheep];
    private readonly WorldMap _map;
    private readonly Vector2 _center;

    /// <param name="center">Place of the pasture in the world.</param>
    public Flock(WorldMap map, Vector2 center)
    {
        _map = map;
        _center = center;
    }

    // Godot needs a constructor without parameters.
    private Flock() : this(WorldGenerator.Generate(0), default) { }

    public override void _Ready()
    {
        YSortEnabled = true;
        for (int i = 0; i < Sheep; i++)
        {
            AddChild(_sheep[i] = Sprites.CreateSheep());
            _sheep[i].Position = _goals[i] = FindPlace() ?? _center;
            _rest[i] = Random.Shared.NextDouble() * MaxRest;
        }
    }

    public override void _Process(double delta)
    {
        for (int i = 0; i < Sheep; i++)
        {
            if (_sheep[i].Position != _goals[i])
            {
                _sheep[i].FlipH = _goals[i].X < _sheep[i].Position.X;
                _sheep[i].Position = _sheep[i].Position.MoveToward(_goals[i], Pace * (float)delta);
                continue;
            }
            _rest[i] -= delta;
            if (_rest[i] > 0) continue;
            _rest[i] = Random.Shared.NextDouble() * MaxRest;
            _goals[i] = FindPlace() ?? _goals[i];
        }
    }

    /// <returns>A free spot near the pasture, or null if none was found at once.</returns>
    private Vector2? FindPlace()
    {
        var place = _center + new Vector2(Random.Shared.NextSingle() * 2 - 1, Random.Shared.NextSingle() * 2 - 1) * Reach;
        TilePos tile = WorldView.ToTile(place);
        return _map.IsWalkable(tile) && !_map.HasTree(tile.X, tile.Y) ? place : null;
    }
}
