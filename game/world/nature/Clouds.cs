using Crownless.Simulation.World;
using Godot;

namespace Crownless;

/// <summary>Soft shadows of clouds that drift across the whole world.</summary>
public partial class Clouds : Node2D
{
    private readonly Vector2 _size;

    public Clouds(WorldMap map)
    {
        _size = new Vector2(map.Width, map.Height) * WorldView.TileSize;
        Material = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/world/nature/clouds.gdshader") };
        ZIndex = 3;
    }

    // Godot needs a constructor without parameters.
    private Clouds() : this(new WorldMap(1, 1, 0)) { }

    public override void _Draw() => DrawRect(new Rect2(Vector2.Zero, _size), Colors.White);
}
