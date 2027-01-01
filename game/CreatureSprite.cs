using System.Collections.Generic;
using Crownless.Simulation;
using Crownless.Simulation.World;
using Godot;

namespace Crownless;

/// <summary>Figure of a person or animal with smooth movement, health bar and a short flash when hit.</summary>
public partial class CreatureSprite : Sprite2D
{
    public const int Height = WorldView.TileSize;

    private const int TileSize = WorldView.TileSize;
    private const float HopHeight = 2f;
    private const float BarWidth = 12f;

    /// <summary>Smaller losses come from hunger and cold, not from a hit.</summary>
    private const float MinHit = 2f;

    private const double FlashSeconds = 0.2;

    /// <summary>The feet stand slightly above the lower edge of the tile.</summary>
    private const float FeetMargin = 3f;

    /// <summary>Rotated around the feet, the figure would otherwise lie beside its tile.</summary>
    private static readonly Vector2 LyingOffset = new(-12, -8);

    private static readonly Color HitColor = new(1f, 0.35f, 0.3f);

    private float _shownHealth = float.NaN;
    private float _healthPart;
    private bool _showsHealth;
    private double _flashLeft;

    private static Texture2D? _shadow;

    public override void _Ready() => AddChild(CreateShadow());

    /// <summary>Flat shadow under the feet of a figure.</summary>
    public static Sprite2D CreateShadow()
    {
        if (_shadow is null)
        {
            Image image = Image.CreateEmpty(12, 4, false, Image.Format.Rgba8);
            image.FillRect(new Rect2I(1, 0, 10, 4), Colors.White);
            image.FillRect(new Rect2I(0, 1, 12, 2), Colors.White);
            _shadow = ImageTexture.CreateFromImage(image);
        }
        return new Sprite2D { Texture = _shadow, Modulate = new Color(0.07f, 0.06f, 0.14f, 0.28f), Position = new Vector2(1, -1), ShowBehindParent = true };
    }

    public override void _Process(double delta)
    {
        if (_flashLeft <= 0) return;
        _flashLeft -= WorldTime.Delta;
        SelfModulate = _flashLeft > 0 ? HitColor : Colors.White;
    }

    /// <param name="tickFraction">Elapsed share of the next tick, for smooth movement.</param>
    /// <param name="isLying">Lies wounded on the ground.</param>
    public void ShowCreature(Creature creature, float tickFraction, bool showsHealth, bool isLying = false)
    {
        Place(creature, tickFraction);
        RotationDegrees = isLying ? 90 : 0;
        if (isLying) Offset = LyingOffset;
        if (creature.Health <= _shownHealth - MinHit) _flashLeft = FlashSeconds;
        float part = creature.Health / creature.MaxHealth;
        bool isChanged = showsHealth != _showsHealth || (showsHealth && !Mathf.IsEqualApprox(part, _healthPart));
        _shownHealth = creature.Health;
        _healthPart = part;
        _showsHealth = showsHealth;
        if (isChanged) QueueRedraw();
    }

    public override void _Draw()
    {
        if (!_showsHealth) return;
        var bar = new Rect2(-BarWidth / 2, -Height - 3, BarWidth, 2);
        DrawRect(bar.Grow(0.5f), new Color(0.1f, 0.07f, 0.08f));
        DrawRect(bar with { Size = new Vector2(BarWidth * _healthPart, 2) }, _healthPart > 0.5f ? Colors.LimeGreen : Colors.OrangeRed);
    }

    /// <returns>The number of the frontmost figure at this place in the world, or null.</returns>
    public static int? FindAt(IReadOnlyDictionary<int, CreatureSprite> sprites, Vector2 worldPosition)
    {
        int? found = null;
        float front = float.MinValue;
        foreach ((int id, CreatureSprite sprite) in sprites)
        {
            Rect2 area = new Rect2(sprite.Position + new Vector2(-TileSize / 2f, -TileSize), TileSize, TileSize).Grow(1);
            if (!area.HasPoint(worldPosition) || sprite.Position.Y <= front) continue;
            found = id;
            front = sprite.Position.Y;
        }
        return found;
    }

    private void Place(Creature creature, float tickFraction)
    {
        Vector2 position = FeetOn(creature.Tile);
        float hop = 0;
        if (creature.NextTile is { } next && creature.StepDuration > 0)
        {
            float progress = Mathf.Min(1f, (creature.StepElapsed + tickFraction) / creature.StepDuration);
            position = position.Lerp(FeetOn(next), progress);
            hop = Mathf.Sin(progress * Mathf.Pi) * HopHeight;
            // Animals and leaders face right in the image, the others face forward.
            if (next.X != creature.Tile.X) FlipH = next.X < creature.Tile.X;
        }
        // Round to whole world pixels so that all pixels lie on the same grid.
        Position = position.Round();
        Offset = new Vector2(-TileSize / 2f, -TileSize - Mathf.Round(hop));
    }

    private static Vector2 FeetOn(TilePos tile) => new((tile.X + 0.5f) * TileSize, (tile.Y + 1) * TileSize - FeetMargin);
}
