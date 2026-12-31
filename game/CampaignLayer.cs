using System.Collections.Generic;
using System.Linq;
using Crownless.Simulation;
using Crownless.Simulation.Combat;
using Crownless.Simulation.World;
using Godot;

namespace Crownless;

/// <summary>Shows the fire of every field camp outside a foreign village.</summary>
public partial class CampaignLayer : Node2D
{
    private readonly Dictionary<int, Sprite2D> _fires = [];

    public override void _Ready() => YSortEnabled = true;

    public void ShowCampaigns(GameState game)
    {
        Campaign[] camping = game.Campaigns.Where(c => c.State == CampaignState.Camping).ToArray();
        foreach (int id in _fires.Keys.Except(camping.Select(c => c.Id)).ToList())
        {
            _fires[id].QueueFree();
            _fires.Remove(id);
        }
        foreach (Campaign campaign in camping)
        {
            if (!_fires.TryGetValue(campaign.Id, out Sprite2D? fire))
            {
                fire = new Sprite2D();
                Sprites.Show(fire, StructureKind.Campfire);
                AddChild(fire);
                _fires[campaign.Id] = fire;
            }
            fire.Position = WorldView.ToPixel(campaign.CampSite) + new Vector2(0, WorldView.TileSize / 2f);
        }
    }
}
