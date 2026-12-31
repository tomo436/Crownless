using Crownless.Simulation.Combat;
using Crownless.Simulation.World;
using Godot;

namespace Crownless;

/// <summary>Shows the bandit camp.</summary>
public partial class CampLayer : Node2D
{
    private readonly Sprite2D _camp = new() { Visible = false };
    private readonly Polygon2D _marker = Sprites.CreateMarker();
    private BanditCamp? _shown;

    public override void _Ready()
    {
        YSortEnabled = true;
        AddChild(_camp);
        AddChild(_marker);
    }

    public void ShowCamp(BanditCamp? camp, bool isSelected)
    {
        _camp.Visible = camp is not null;
        _marker.Visible = camp is not null && isSelected;
        if (camp is null || camp == _shown) return;
        _shown = camp;
        Sprites.ShowCamp(_camp);
        _camp.Position = new Vector2(camp.Position.X + BanditCamp.Size / 2f, camp.Position.Y + BanditCamp.Size) * WorldView.TileSize;
        _marker.Position = _camp.Position + new Vector2(0, -BanditCamp.Size * WorldView.TileSize - 2);
    }
}
