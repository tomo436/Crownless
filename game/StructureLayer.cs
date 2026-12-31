using System.Collections.Generic;
using System.Linq;
using Crownless.Simulation;
using Crownless.Simulation.World;
using Godot;

namespace Crownless;

/// <summary>Shows buildings and construction sites. Construction sites grow from bottom to top.</summary>
public partial class StructureLayer : Node2D
{
    private const float FullFire = 100f;

    private readonly Dictionary<int, View> _views = [];
    private readonly Dictionary<int, Flock> _flocks = [];
    private readonly Polygon2D _marker = Sprites.CreateMarker();

    /// <param name="Plan">Pale image of the finished building behind the construction site.</param>
    private sealed record View(Sprite2D Sprite, Sprite2D Plan, Flames Flames);

    public override void _Ready()
    {
        YSortEnabled = true;
        AddChild(_marker);
    }

    public void ShowStructures(GameState game, int? selectedId)
    {
        IReadOnlyList<Structure> structures = game.Map.Structures;
        foreach (int id in _views.Keys.Except(structures.Select(s => s.Id)).ToList())
        {
            _views[id].Sprite.QueueFree();
            _views.Remove(id);
            if (_flocks.Remove(id, out Flock? flock)) flock.QueueFree();
        }

        _marker.Visible = false;
        bool hasVassals = game.Vassals.Any();
        foreach (Structure structure in structures)
        {
            if (!_views.TryGetValue(structure.Id, out View? view)) view = AddView(structure);
            if (structure.Kind == StructureKind.LeaderHouse && hasVassals) Sprites.ShowRoyalHall(view.Sprite);
            else if (structure.Kind == StructureKind.Wall && IsCovered(structures, structure)) Sprites.ShowWallTop(view.Sprite, structure.BuildProgress);
            else Sprites.Show(view.Sprite, structure.Kind, IsActive(game, structure), structure.BuildProgress);
            if (structure is { Kind: StructureKind.Pasture, IsBuilt: true } && !_flocks.ContainsKey(structure.Id)) AddChild(_flocks[structure.Id] = new Flock(game.Map, view.Sprite.Position));
            view.Plan.Visible = !structure.IsBuilt;
            view.Flames.Strength = structure.Fire / FullFire;

            if (structure.Id != selectedId) continue;
            _marker.Visible = true;
            _marker.Position = view.Sprite.Position + new Vector2(0, -Structure.Size * WorldView.TileSize - 2);
        }
    }

    private View AddView(Structure structure)
    {
        var sprite = new Sprite2D
        {
            Position = new Vector2(structure.Position.X + Structure.Size / 2f, structure.Position.Y + Structure.Size) * WorldView.TileSize,
        };
        var plan = new Sprite2D { Modulate = new Color(1, 1, 1, 0.35f), ShowBehindParent = true };
        Sprites.Show(plan, structure.Kind);
        sprite.AddChild(plan);
        var flames = new Flames { Strength = 0 };
        sprite.AddChild(flames);
        AddChild(sprite);
        return _views[structure.Id] = new View(sprite, plan, flames);
    }

    /// <summary>Whether another piece of wall stands directly in front of this one.</summary>
    private static bool IsCovered(IReadOnlyList<Structure> structures, Structure wall) =>
        structures.Any(s => s is { Kind: StructureKind.Wall, IsBuilt: true } && s.Position == wall.Position with { Y = wall.Position.Y + Structure.Size });

    private static bool IsActive(GameState game, Structure structure) => structure.Kind switch
    {
        StructureKind.Campfire => game.FireBurns,
        StructureKind.CharcoalKiln => game.Residents.Any(r => r.EmployerId == structure.Id),
        _ => true,
    };
}
