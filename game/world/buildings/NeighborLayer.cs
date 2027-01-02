using System;
using System.Collections.Generic;
using System.Linq;
using Crownless.Simulation;
using Crownless.Simulation.Neighbors;
using Crownless.Simulation.World;
using Godot;

namespace Crownless;

/// <summary>
/// Shows the neighbouring villages. Their people exist only in the image: the more residents a village has, the more walk around.
/// </summary>
public partial class NeighborLayer : Node2D
{
    private const int TileSize = WorldView.TileSize;
    private const int ResidentsPerFigure = 2;
    private const double StepTicks = 5;
    private const int MaxRestTicks = 60;
    private const int RestPercent = 50;

    private readonly Dictionary<int, View> _views = [];
    private readonly Polygon2D _marker = Sprites.CreateMarker();

    /// <summary>Flies in the capital while there are vassals.</summary>
    private readonly Sprite2D _capitalBanner = Sprites.CreateBanner();

    /// <summary>Only for the image, therefore independent of the simulation's random numbers.</summary>
    private readonly Random _random = new(1);

    private sealed class View
    {
        public required BuildingSprite Fire { get; init; }
        public required Sprite2D Banner { get; init; }
        public List<BuildingSprite> Houses { get; } = [];
        public List<Figure> Figures { get; } = [];

        /// <summary>How many houses have things standing around them.</summary>
        public int Furnished { get; set; }
    }

    private sealed class Figure
    {
        public required Sprite2D Sprite { get; init; }
        public TilePos Tile { get; set; }
        public TilePos Next { get; set; }
        public TilePos Goal { get; set; }
        public double StepStart { get; set; }
        public double RestUntil { get; set; }
    }

    public override void _Ready()
    {
        YSortEnabled = true;
        AddChild(_marker);
        AddChild(_capitalBanner);
    }

    /// <summary>Houses and fires, at most once per tick.</summary>
    public void ShowNeighbors(GameState game, int? selectedId)
    {
        _marker.Visible = false;
        TilePos? fire = game.Map.Structures.FirstOrDefault(s => s.Kind == StructureKind.Campfire)?.Position;
        // The lord's colour flies above a vassal, including your village.
        Color? own = game.Lord is { } lord && game.FindKingdom(lord.KingdomId) is { } ruler ? Ui.KingdomColors[ruler.Color] : game.Vassals.Any() ? GetOwnColor(game) : null;
        ShowBanner(_capitalBanner, fire, own);
        foreach (Neighbor neighbor in game.Neighbors)
        {
            if (!_views.TryGetValue(neighbor.Id, out View? view)) _views[neighbor.Id] = view = new View { Fire = AddBuilding(neighbor.Center), Banner = AddBanner() };
            ShowBanner(view.Banner, neighbor.Center, neighbor.Vassalage is not null ? GetOwnColor(game) : game.KingdomOf(neighbor) is { } kingdom ? Ui.KingdomColors[kingdom.Color] : null);
            Sprites.Show(view.Fire, StructureKind.Campfire, isActive: !neighbor.IsAbandoned);
            view.Fire.HasShadow = false;
            view.Fire.IsSmoking = !neighbor.IsAbandoned;
            view.Fire.Light = neighbor.IsAbandoned ? 0 : 1;
            view.Fire.Refresh();
            foreach (TilePos house in neighbor.Houses.Skip(view.Houses.Count)) view.Houses.Add(AddBuilding(house));
            bool isSnowy = Climates.IsSnowy(game.Date.Season, neighbor.Biome);
            for (int i = 0; i < view.Houses.Count; i++)
            {
                BuildingSprite house = view.Houses[i];
                bool isInhabited = i < neighbor.InhabitedHouses;
                Sprites.ShowNeighborHouse(house, neighbor.Biome, neighbor.Id + i, isInhabited);
                house.Refresh();
                house.ShowSnow(isSnowy);
                house.IsSmoking = isInhabited && (i + neighbor.Id) % 3 == 0;
                house.Light = isInhabited ? 0.6f : 0;
                if (view.Furnished > i) continue;
                view.Furnished = i + 1;
                house.SetProps(StructureKind.Hut, neighbor.Id * 31 + i, place => game.Map.IsWalkable(WorldView.ToTile(place)) && !neighbor.Houses.Any(h => Contains(h, WorldView.ToTile(place))));
            }

            if (neighbor.Id != selectedId) continue;
            _marker.Visible = true;
            _marker.Position = view.Fire.Position + new Vector2(0, -Structure.Size * TileSize - 2);
        }
    }

    /// <summary>Moves the people, but only in villages currently in view.</summary>
    public void ShowFigures(GameState game, float tickFraction)
    {
        double time = game.Date.Tick + tickFraction;
        Rect2 visible = (GetCanvasTransform().AffineInverse() * GetViewportRect()).Grow(TileSize);
        foreach (Neighbor neighbor in game.Neighbors)
        {
            if (!_views.TryGetValue(neighbor.Id, out View? view)) continue;
            Vector2 center = WorldView.ToPixel(neighbor.Center);
            if (!visible.Intersects(new Rect2(center, Vector2.Zero).Grow(Neighbor.Radius * TileSize))) continue;

            // While there is fighting, all the unarmed hide in the houses.
            int count = neighbor.Battle is not null ? 0 : (neighbor.Residents + ResidentsPerFigure - 1) / ResidentsPerFigure;
            while (view.Figures.Count > count)
            {
                view.Figures[^1].Sprite.QueueFree();
                view.Figures.RemoveAt(view.Figures.Count - 1);
            }
            while (view.Figures.Count < count) view.Figures.Add(AddFigure(game.Map, neighbor, time));
            foreach (Figure figure in view.Figures) Move(game.Map, neighbor, figure, time);
        }
    }

    private Sprite2D AddBanner()
    {
        Sprite2D banner = Sprites.CreateBanner();
        AddChild(banner);
        return banner;
    }

    private static Color? GetOwnColor(GameState game) => game.Realm is { } realm ? Ui.RealmColors[realm.Color] : null;

    /// <summary>Stands to the left of the village fire.</summary>
    /// <param name="color">Colour of the kingdom, or null if no banner flies there.</param>
    private static void ShowBanner(Sprite2D banner, TilePos? fire, Color? color)
    {
        banner.Visible = fire is not null && color is not null;
        if (fire is not { } place || color is not { } cloth) return;
        banner.Texture = Sprites.GetBanner(cloth);
        banner.Position = new Vector2(place.X - 0.25f, place.Y + Structure.Size - 0.5f) * TileSize;
    }

    private static bool Contains(TilePos corner, TilePos tile) => tile.X >= corner.X && tile.Y >= corner.Y && tile.X < corner.X + Structure.Size && tile.Y < corner.Y + Structure.Size;

    private BuildingSprite AddBuilding(TilePos corner)
    {
        var sprite = new BuildingSprite { Position = new Vector2(corner.X + Structure.Size / 2f, corner.Y + Structure.Size) * TileSize };
        AddChild(sprite);
        return sprite;
    }

    private Figure AddFigure(WorldMap map, Neighbor neighbor, double time)
    {
        var sprite = new Sprite2D();
        Sprites.ShowVillager(sprite, _random.Next(64), isFemale: _random.Next(2) == 0);
        sprite.AddChild(CreatureSprite.CreateShadow());
        AddChild(sprite);
        TilePos tile = PickPlace(map, neighbor);
        return new Figure { Sprite = sprite, Tile = tile, Next = tile, Goal = PickPlace(map, neighbor), StepStart = time, RestUntil = time + _random.Next(MaxRestTicks / 2) };
    }

    private void Move(WorldMap map, Neighbor neighbor, Figure figure, double time)
    {
        if (time >= figure.StepStart + StepTicks)
        {
            figure.Tile = figure.Next;
            // If something was built here in the meantime, continue at another place.
            if (!map.IsWalkable(figure.Tile)) figure.Tile = figure.Next = figure.Goal = PickPlace(map, neighbor);
            if (time >= figure.RestUntil) TakeStep(map, neighbor, figure, time);
        }

        Vector2 position = FeetOn(figure.Tile);
        float hop = 0;
        if (figure.Next != figure.Tile)
        {
            float progress = Mathf.Clamp((float)((time - figure.StepStart) / StepTicks), 0, 1);
            position = position.Lerp(FeetOn(figure.Next), progress);
            hop = Mathf.Round(Mathf.Sin(progress * Mathf.Pi) * 2);
        }
        figure.Sprite.Position = position.Round();
        figure.Sprite.Offset = new Vector2(-TileSize / 2f, -TileSize - hop);
    }

    private void TakeStep(WorldMap map, Neighbor neighbor, Figure figure, double time)
    {
        var toward = new TilePos(figure.Tile.X + Math.Sign(figure.Goal.X - figure.Tile.X), figure.Tile.Y + Math.Sign(figure.Goal.Y - figure.Tile.Y));
        TilePos[] steps = [toward, new(toward.X, figure.Tile.Y), new(figure.Tile.X, toward.Y)];
        TilePos next = steps.FirstOrDefault(s => s != figure.Tile && map.IsWalkable(s)
            && map.IsWalkable(new TilePos(s.X, figure.Tile.Y)) && map.IsWalkable(new TilePos(figure.Tile.X, s.Y)), figure.Tile);
        if (next == figure.Tile)
        {
            // Arrived or facing a wall: rest and look for a new destination.
            figure.Goal = PickPlace(map, neighbor);
            if (_random.Next(100) < RestPercent) figure.RestUntil = time + _random.Next(MaxRestTicks);
        }
        figure.Next = next;
        figure.StepStart = time;
        if (next.X != figure.Tile.X) figure.Sprite.FlipH = next.X < figure.Tile.X;
    }

    /// <summary>A free tile by the fire, on the road or in front of a house.</summary>
    private TilePos PickPlace(WorldMap map, Neighbor neighbor)
    {
        List<TilePos> corners = neighbor.Houses.Take(neighbor.InhabitedHouses).Append(neighbor.Center).ToList();
        for (int i = 0; i < 20; i++)
        {
            TilePos corner = corners[_random.Next(corners.Count)];
            var place = new TilePos(corner.X + _random.Next(-1, Structure.Size + 1), corner.Y + Structure.Size + _random.Next(2));
            if (map.IsWalkable(place)) return place;
        }
        return neighbor.Center with { Y = neighbor.Center.Y + Structure.Size };
    }

    private static Vector2 FeetOn(TilePos tile) => new((tile.X + 0.5f) * TileSize, (tile.Y + 1) * TileSize - 3);
}
