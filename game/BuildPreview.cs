using System.Linq;
using Crownless.Simulation;
using Crownless.Simulation.World;
using Godot;

namespace Crownless;

/// <summary>Shows under the mouse where a building would go and whether that is possible.</summary>
public partial class BuildPreview : Node2D
{
    private const double SecondsBetweenChecks = 0.2;
    private const int TileSize = WorldView.TileSize;

    private static readonly Color Allowed = new(0.3f, 0.9f, 0.3f, 0.45f);
    private static readonly Color Forbidden = new(0.95f, 0.25f, 0.2f, 0.45f);

    private readonly Sprite2D _sprite = new() { Modulate = new Color(1, 1, 1, 0.75f) };
    private double _untilCheck;

    public StructureKind? Kind { get; private set; }
    public TilePos Tile { get; private set; }
    public PlacementResult Result { get; private set; }

    public override void _Ready()
    {
        ZIndex = 2;
        Visible = false;
        AddChild(_sprite);
    }

    public void Start(StructureKind kind)
    {
        Kind = kind;
        Visible = true;
        Sprites.Show(_sprite, kind);
        _untilCheck = 0;
    }

    public void Stop()
    {
        Kind = null;
        Visible = false;
    }

    /// <summary>Checks again whenever the mouse moves to another tile, otherwise only now and then.</summary>
    public void Update(GameState game, Vector2 mouse, double delta)
    {
        if (Kind is not { } kind) return;

        Vector2 corner = (mouse / TileSize - Vector2.One * Structure.Size / 2f).Round();
        var tile = new TilePos((int)corner.X, (int)corner.Y);
        _untilCheck -= delta;
        if (tile == Tile && _untilCheck > 0) return;

        Tile = tile;
        Result = game.CheckPlacement(kind, tile);
        _untilCheck = SecondsBetweenChecks;
        Position = corner * TileSize;
        _sprite.Position = new Vector2(Structure.Size / 2f, Structure.Size) * TileSize;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (Kind is not { } kind) return;

        Color color = Result == PlacementResult.Ok ? Allowed : Forbidden;
        foreach (TilePos tile in Structure.GetFootprint(kind).Tiles.Concat(Structure.GetFootprint(kind).Fields))
        {
            DrawRect(new Rect2(tile.X * TileSize, tile.Y * TileSize, TileSize, TileSize), color);
        }
    }
}
