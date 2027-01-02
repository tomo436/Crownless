using System.Collections.Generic;
using System.Linq;
using Crownless.Simulation;
using Crownless.Simulation.People;
using Crownless.Simulation.Time;
using Crownless.Simulation.World;
using Godot;

namespace Crownless;

/// <summary>Shows buildings and construction sites. Construction sites grow from bottom to top.</summary>
public partial class StructureLayer : Node2D
{
    private const float FullFire = 100f;
    private const float FarmReach = 30f, PastureReach = 44f;

    private readonly Dictionary<int, View> _views = [];
    private readonly Dictionary<int, Flock> _flocks = [];
    private readonly Polygon2D _marker = Sprites.CreateMarker();

    /// <param name="Plan">Pale image of the finished building behind the construction site.</param>
    private sealed record View(BuildingSprite Sprite, Sprite2D Plan, Flames Flames)
    {
        /// <summary>Whether the things around it were put up already.</summary>
        public bool IsFurnished { get; set; }
    }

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
            _views[id].Sprite.Remove();
            _views.Remove(id);
            if (_flocks.Remove(id, out Flock? flock)) flock.QueueFree();
        }

        _marker.Visible = false;
        bool hasVassals = game.Vassals.Any();
        bool isCold = game.Date.Season is Season.Autumn or Season.Winter, isSnowy = Climates.IsSnowy(game);
        HashSet<int> busy = game.Residents.Where(r => r.Activity == Activity.Working && r.EmployerId is not null).Select(r => r.EmployerId!.Value).ToHashSet();
        foreach (Structure structure in structures)
        {
            if (!_views.TryGetValue(structure.Id, out View? view)) view = AddView(structure);
            if (structure.Kind == StructureKind.LeaderHouse && hasVassals) Sprites.ShowRoyalHall(view.Sprite);
            else if (structure.Kind == StructureKind.Wall && IsCovered(structures, structure)) Sprites.ShowWallTop(view.Sprite, structure.BuildProgress);
            else Sprites.Show(view.Sprite, structure.Kind, IsActive(game, structure), structure.BuildProgress, structure.Id);
            view.Sprite.Refresh();
            view.Sprite.ShowSnow(isSnowy && structure.Kind != StructureKind.Campfire);
            if (structure.IsBuilt) Enliven(game, structure, view, isCold, busy.Contains(structure.Id));
            view.Plan.Visible = !structure.IsBuilt;
            view.Flames.Strength = structure.Fire / FullFire;

            if (structure.Id != selectedId) continue;
            _marker.Visible = true;
            _marker.Position = view.Sprite.Position + new Vector2(0, -Structure.Size * WorldView.TileSize - 2);
        }
    }

    /// <summary>Everything that belongs to a finished building in use.</summary>
    private void Enliven(GameState game, Structure structure, View view, bool isCold, bool isBusy)
    {
        if (!view.IsFurnished)
        {
            view.IsFurnished = true;
            view.Sprite.SetProps(structure.Kind, structure.Id, place => IsFree(game.Map, place));
            if (structure.Kind == StructureKind.Pasture) _flocks[structure.Id] = new Flock(game.Map, view.Sprite.Position, Critter.Sheep, count: 4, PastureReach, pace: 9);
            else if (structure.Kind == StructureKind.Farmhouse) _flocks[structure.Id] = new Flock(game.Map, view.Sprite.Position, Critter.Chicken, count: 4, FarmReach, pace: 13);
            if (_flocks.TryGetValue(structure.Id, out Flock? flock)) AddChild(flock);
        }
        bool isHome = structure.Kind is StructureKind.Hut or StructureKind.LeaderHouse or StructureKind.Townhouse;
        view.Sprite.IsSmoking = structure.Kind switch
        {
            StructureKind.Campfire => game.FireBurns,
            StructureKind.Bakery or StructureKind.Smithy or StructureKind.CharcoalKiln => isBusy,
            _ => isHome && (isCold || DayLight.Darkness > 0.3f),
        };
        view.Sprite.Light = structure.Kind switch
        {
            StructureKind.Campfire => game.FireBurns ? 1 : 0,
            StructureKind.Smithy or StructureKind.Bakery or StructureKind.CharcoalKiln => isBusy ? 0.9f : 0.3f,
            StructureKind.Wall or StructureKind.Well or StructureKind.Pasture or StructureKind.Quarry => 0,
            _ => isHome ? 0.7f : 0.4f,
        };
    }

    /// <summary>Things must not stand in another building, a tree or a field.</summary>
    private static bool IsFree(WorldMap map, Vector2 place)
    {
        TilePos tile = WorldView.ToTile(place - new Vector2(0, 2));
        return map.IsWalkable(tile) && !map.HasTree(tile.X, tile.Y) && map.GetTerrain(tile.X, tile.Y) != Terrain.Field && map.FindStructureAt(tile) is null;
    }

    private View AddView(Structure structure)
    {
        var sprite = new BuildingSprite
        {
            HasShadow = structure.Kind is not (StructureKind.Campfire or StructureKind.Wall),
            Position = new Vector2(structure.Position.X + Structure.Size / 2f, structure.Position.Y + Structure.Size) * WorldView.TileSize,
        };
        var plan = new Sprite2D { Modulate = new Color(1, 1, 1, 0.35f), ShowBehindParent = true };
        Sprites.Show(plan, structure.Kind, variant: structure.Id);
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
