using System;
using Crownless.Simulation.World;
using Godot;

namespace Crownless;

/// <summary>Farm animals that wander around their building. They exist only in the picture.</summary>
public partial class Flock : Node2D
{
    private const float MaxRest = 6f;

    private readonly WorldMap _map;
    private readonly Vector2 _center;
    private readonly float _reach, _pace;
    private readonly Sprite2D[] _animals;
    private readonly Vector2[] _goals;
    private readonly double[] _rest;

    /// <param name="reach">How far they go, in pixels.</param>
    public Flock(WorldMap map, Vector2 center, Critter kind, int count, float reach, float pace)
    {
        (_map, _center, _reach, _pace) = (map, center, reach, pace);
        _animals = new Sprite2D[count];
        _goals = new Vector2[count];
        _rest = new double[count];
        for (int i = 0; i < count; i++) _animals[i] = Critters.Create(kind, i);
    }

    // Godot needs a constructor without parameters.
    private Flock() : this(new WorldMap(1, 1, 0), default, Critter.Sheep, 0, 0, 0) { }

    public override void _Ready()
    {
        YSortEnabled = true;
        for (int i = 0; i < _animals.Length; i++)
        {
            AddChild(_animals[i]);
            _animals[i].Position = _goals[i] = FindPlace() ?? _center;
            _rest[i] = Random.Shared.NextDouble() * MaxRest;
        }
    }

    public override void _Process(double delta)
    {
        if (WorldTime.Delta <= 0) return;
        for (int i = 0; i < _animals.Length; i++)
        {
            Sprite2D animal = _animals[i];
            if (animal.Position != _goals[i])
            {
                animal.FlipH = _goals[i].X < animal.Position.X;
                animal.Position = animal.Position.MoveToward(_goals[i], _pace * (float)WorldTime.Delta);
                continue;
            }
            _rest[i] -= WorldTime.Delta;
            if (_rest[i] > 0) continue;
            _rest[i] = Random.Shared.NextDouble() * MaxRest;
            _goals[i] = FindPlace() ?? _goals[i];
        }
    }

    /// <returns>A free spot near the building, or null if none was found at once.</returns>
    private Vector2? FindPlace()
    {
        var place = _center + new Vector2(Random.Shared.NextSingle() * 2 - 1, Random.Shared.NextSingle() * 2 - 1) * _reach;
        TilePos tile = WorldView.ToTile(place);
        return _map.IsWalkable(tile) && !_map.HasTree(tile.X, tile.Y) ? place : null;
    }
}
