using System.Collections.Generic;
using System.Linq;
using Crownless.Simulation;
using Crownless.Simulation.Combat;
using Godot;

namespace Crownless;

/// <summary>Shows wolves, bears, bandits and defenders of foreign villages.</summary>
public partial class EnemyLayer : Node2D
{
    private readonly Dictionary<int, CreatureSprite> _sprites = [];
    private readonly Polygon2D _marker = Sprites.CreateMarker();

    public override void _Ready()
    {
        YSortEnabled = true;
        AddChild(_marker);
    }

    public void ShowEnemies(GameState game, float tickFraction, int? selectedId)
    {
        foreach (int id in _sprites.Keys.Except(game.Enemies.Select(a => a.Id)).ToList())
        {
            _sprites[id].QueueFree();
            _sprites.Remove(id);
        }

        _marker.Visible = false;
        foreach (Enemy enemy in game.Enemies)
        {
            if (!_sprites.TryGetValue(enemy.Id, out CreatureSprite? sprite))
            {
                sprite = new CreatureSprite();
                Sprites.Show(sprite, enemy);
                _sprites.Add(enemy.Id, sprite);
                AddChild(sprite);
            }
            bool isLying = enemy is Defender { State: DefenderState.Down };
            sprite.ShowCreature(enemy, tickFraction, showsHealth: enemy.Health < enemy.MaxHealth && !isLying, isLying);

            if (enemy.Id != selectedId) continue;
            _marker.Visible = true;
            _marker.Position = sprite.Position + new Vector2(0, -CreatureSprite.Height - 4);
        }
    }

    /// <returns>The number of the frontmost enemy at this place in the world, or null.</returns>
    public int? FindAt(Vector2 worldPosition) => CreatureSprite.FindAt(_sprites, worldPosition);
}
