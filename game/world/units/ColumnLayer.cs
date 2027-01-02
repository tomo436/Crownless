using System;
using System.Collections.Generic;
using System.Linq;
using Crownless.Simulation;
using Crownless.Simulation.Economy;
using Crownless.Simulation.Neighbors;
using Crownless.Simulation.People;
using Crownless.Simulation.Realms;
using Crownless.Simulation.World;
using Godot;

namespace Crownless;

/// <summary>
/// Shows armies of foreign kingdoms and settlers on the road. The simulation only knows the front of the column,
/// the people behind it exist only in the image.
/// </summary>
public partial class ColumnLayer : Node2D
{
    private const int TileSize = WorldView.TileSize;
    private const int LooksPerSheet = 64;

    /// <summary>Two walk side by side, slightly apart.</summary>
    private const float SideOffset = 5f;
    private const float HopHeight = 2f;
    private const float FeetMargin = 3f;

    private readonly Dictionary<Column, View> _views = [];
    private readonly Polygon2D _marker = Sprites.CreateMarker();

    private sealed class View
    {
        public required Sprite2D Banner { get; init; }
        public List<Sprite2D> Figures { get; } = [];

        /// <summary>For whom the figures are dressed.</summary>
        public string People { get; set; } = "";
    }

    public override void _Ready()
    {
        YSortEnabled = true;
        AddChild(_marker);
    }

    public void ShowColumns(GameState game, float tickFraction, Column? selected)
    {
        _marker.Visible = false;
        List<Column> columns = game.Columns.ToList();
        foreach (Column gone in _views.Keys.Except(columns).ToList())
        {
            View old = _views[gone];
            foreach (Sprite2D sprite in old.Figures.Append(old.Banner)) sprite.QueueFree();
            _views.Remove(gone);
        }
        foreach (Column column in columns)
        {
            if (!_views.TryGetValue(column, out View? view))
            {
                _views[column] = view = new View { Banner = Sprites.CreateBanner() };
                AddChild(view.Banner);
            }
            if (column is March march) Dress(game, march, view, GetColor(game, column)!.Value);
            else if (column is Settlers settlers) Dress(settlers, view);
            Show(game, column, view, tickFraction, column == selected);
        }
    }

    /// <returns>The column at this place in the world, or null.</returns>
    public Column? FindAt(Vector2 worldPosition)
    {
        foreach ((Column column, View view) in _views)
        {
            if (view.Figures.Exists(f => f.Visible && new Rect2(f.Position + new Vector2(-TileSize / 2f, -TileSize), TileSize, TileSize).Grow(2).HasPoint(worldPosition))) return column;
        }
        return null;
    }

    /// <summary>Colour of the kingdom, or of your realm for your settlers. Other settlers belong to nobody yet.</summary>
    private static Color? GetColor(GameState game, Column column) => column switch
    {
        March => Ui.KingdomColors[game.Kingdoms.First(k => k.March == column).Color],
        Settlers { AreYours: true } when game.Realm is { } realm => Ui.RealmColors[realm.Color],
        _ => null,
    };

    private void Show(GameState game, Column column, View view, float tickFraction, bool isSelected)
    {
        float progress = column.NextStep == column.Step ? 0 : Math.Min(1f, (column.StepElapsed + tickFraction) / game.GetStepDuration(column));
        float front = column.Step + (column.NextStep - column.Step) * progress;
        float hop = Mathf.Round(Mathf.Sin(progress * Mathf.Pi) * HopHeight);
        for (int i = 0; i < view.Figures.Count; i++)
        {
            // On the way home the last ones are in front, so nobody has to jump past the others.
            float place = front - i / 2;
            Sprite2D figure = view.Figures[i];
            figure.Visible = place >= 0;
            if (!figure.Visible) continue;
            int tile = (int)place;
            Vector2 from = FeetOn(column.Route[tile]), to = FeetOn(column.Route[Math.Min(tile + 1, column.Route.Count - 1)]);
            figure.Position = (from.Lerp(to, place - tile) + new Vector2(i % 2 == 0 ? -SideOffset : SideOffset, i % 2)).Round();
            figure.Offset = new Vector2(-TileSize / 2f, -TileSize - hop);
            if (to.X != from.X) figure.FlipH = to.X < from.X != column.IsReturning;
        }
        Vector2 leader = view.Figures[0].Position;
        Color? color = GetColor(game, column);
        view.Banner.Visible = view.Figures[0].Visible && color is not null;
        if (color is { } cloth) view.Banner.Texture = Sprites.GetBanner(cloth);
        view.Banner.Position = leader + new Vector2(-6, 1);
        if (!isSelected) return;
        _marker.Visible = true;
        _marker.Position = leader + new Vector2(0, -TileSize - 6);
    }

    /// <summary>One figure per person, armed as far as the weapons of their village go.</summary>
    private void Dress(GameState game, March march, View view, Color color)
    {
        string people = string.Join(" ", march.Contingents);
        if (view.People == people) return;
        view.People = people;
        SetCount(view, march.Size);
        int next = 0;
        foreach (Contingent contingent in march.Contingents)
        {
            Stock stock = game.FindNeighbor(contingent.VillageId)!.Stock;
            int swords = stock[Simulation.Economy.Resource.Swords], bows = stock[Simulation.Economy.Resource.Bows];
            for (int i = 0; i < contingent.Count; i++)
            {
                Weapon weapon = i < swords ? Weapon.Sword : i < swords + bows ? Weapon.Bow : Weapon.None;
                Sprites.ShowMarcher(view.Figures[next++], weapon, (contingent.VillageId * 7 + i * 5) % LooksPerSheet, color);
            }
        }
    }

    private void Dress(Settlers settlers, View view)
    {
        if (view.Figures.Count == settlers.Count) return;
        SetCount(view, settlers.Count);
        for (int i = 0; i < settlers.Count; i++) Sprites.ShowVillager(view.Figures[i], (settlers.Center.X + i * 5) % LooksPerSheet, isFemale: i % 2 == 1);
    }

    private void SetCount(View view, int count)
    {
        while (view.Figures.Count > count)
        {
            view.Figures[^1].QueueFree();
            view.Figures.RemoveAt(view.Figures.Count - 1);
        }
        while (view.Figures.Count < count)
        {
            var figure = new Sprite2D();
            figure.AddChild(CreatureSprite.CreateShadow());
            AddChild(figure);
            view.Figures.Add(figure);
        }
    }

    private static Vector2 FeetOn(TilePos tile) => new((tile.X + 0.5f) * TileSize, (tile.Y + 1) * TileSize - FeetMargin);
}
