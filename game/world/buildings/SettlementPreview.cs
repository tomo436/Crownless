using System.Collections.Generic;
using System.Linq;
using Crownless.Simulation;
using Crownless.Simulation.Neighbors;
using Crownless.Simulation.World;
using Godot;

namespace Crownless;

/// <summary>Shows under the mouse where a daughter village would stand and whether there is room for it.</summary>
public partial class SettlementPreview : Node2D
{
    private const double SecondsBetweenChecks = 0.2;
    private const int TileSize = WorldView.TileSize;

    private static readonly Color Allowed = new(0.3f, 0.9f, 0.3f, 0.45f);
    private static readonly Color Forbidden = new(0.95f, 0.25f, 0.2f, 0.45f);

    private readonly Sprite2D _fire = new() { Modulate = new Color(1, 1, 1, 0.75f), Position = new Vector2(Structure.Size / 2f, Structure.Size) * TileSize };
    private IReadOnlyList<TilePos> _plots = [];
    private double _untilCheck;

    /// <summary>Follows the mouse. Otherwise it is hidden or shows the chosen place.</summary>
    public bool IsChoosing { get; private set; }

    public TilePos Center { get; private set; }
    public SettleProblem Problem { get; private set; }

    public override void _Ready()
    {
        ZIndex = 2;
        Visible = false;
        AddChild(_fire);
        Sprites.Show(_fire, StructureKind.Campfire);
    }

    public void Start()
    {
        IsChoosing = Visible = true;
        _untilCheck = 0;
    }

    /// <summary>The place is chosen and no longer follows the mouse.</summary>
    public void Fix() => IsChoosing = false;

    public void Stop() => IsChoosing = Visible = false;

    /// <summary>Checks again whenever the mouse moves to another tile, otherwise only now and then.</summary>
    public void Update(GameState game, Vector2 mouse, double delta)
    {
        if (!IsChoosing) return;
        Vector2 corner = (mouse / TileSize - Vector2.One * Structure.Size / 2f).Round();
        var center = new TilePos((int)corner.X, (int)corner.Y);
        _untilCheck -= delta;
        if (center == Center && _untilCheck > 0) return;

        Center = center;
        Problem = game.CheckSite(center);
        _plots = game.FindPlots(center);
        _untilCheck = SecondsBetweenChecks;
        Position = corner * TileSize;
        QueueRedraw();
    }

    public override void _Draw()
    {
        Color color = Problem == SettleProblem.None ? Allowed : Forbidden;
        var house = new Vector2(Structure.Size, Structure.Size) * TileSize;
        DrawRect(new Rect2(Vector2.Zero, house), color);
        foreach (TilePos plot in _plots.Select(p => new TilePos(p.X - Center.X, p.Y - Center.Y))) DrawRect(new Rect2(new Vector2(plot.X, plot.Y) * TileSize, house), color);
    }
}
