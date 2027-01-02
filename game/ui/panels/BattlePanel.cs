using System;
using System.Collections.Generic;
using Crownless.Simulation;
using Crownless.Simulation.Combat;
using Crownless.Simulation.Economy;
using Crownless.Simulation.Neighbors;
using Godot;

namespace Crownless;

/// <summary>After a victory: what happens to the village and the wounded defenders?</summary>
public partial class BattlePanel : PanelContainer
{
    private Label _title = null!, _loot = null!;
    private Button _captives = null!, _plunder = null!, _spare = null!;
    private bool _takesCaptives;
    private int? _shownId;
    private GameState? _game;
    private Campaign? _campaign;

    /// <summary>What happens to the village and whether captives are taken along.</summary>
    public event Action<Settlement, bool>? DecisionMade;

    public override void _Ready()
    {
        VBoxContainer rows = Ui.AddRows(this);
        _title = Ui.AddTitle(rows);
        Ui.AddLabel(rows).Text = L.T("The village lays down its arms.\nWhat should happen? Your campaign\nthen heads home.");
        _captives = Ui.AddToggle(rows, "");
        _captives.TooltipText = L.F($"Wounded defenders. They eat with you and may leave after {Captive.MaxDays} days.\nUntil then you can release them, return them for ransom or persuade them.");
        _captives.Pressed += ToggleCaptives;
        Button subjugate = Ui.AddButton(rows, L.T("Subjugate"));
        subjugate.TooltipText = L.F($"The village becomes your vassal and pays tribute. All its people stay there, including the wounded.\nReputation: {GameState.SubjugateReputation:F0}, the other villages resent this less than plundering.");
        subjugate.Pressed += () => DecisionMade?.Invoke(Settlement.Subjugate, false);
        _loot = Ui.AddLabel(rows);
        _plunder = Ui.AddButton(rows, L.T("Plunder"));
        _plunder.TooltipText = L.T("Your reputation drops sharply once more, and all other villages resent it.");
        _plunder.Pressed += () => DecisionMade?.Invoke(Settlement.Plunder, _takesCaptives);
        _spare = Ui.AddButton(rows, L.T("Spare the village"));
        _spare.TooltipText = L.T("You take no supplies. Reputation and relationships suffer no further.");
        _spare.Pressed += () => DecisionMade?.Invoke(Settlement.Spare, _takesCaptives);
        Visible = false;
    }

    /// <param name="campaign">The victorious campaign, or null if the panel is closed.</param>
    public void ShowState(GameState game, Campaign? campaign)
    {
        Neighbor? village = campaign is null ? null : game.FindNeighbor(campaign.NeighborId);
        bool canDecide = village?.Battle is { IsWon: true } battle && battle.CampaignId == campaign!.Id;
        Visible = canDecide;
        if (!canDecide)
        {
            _shownId = null;
            return;
        }
        if (_shownId != campaign!.Id) _takesCaptives = false;
        _shownId = campaign.Id;
        _game = game;
        _campaign = campaign;

        _title.Text = L.F($"{village!.Name} surrenders");
        int captives = game.CountPossibleCaptives(campaign);
        _captives.Visible = captives > 0;
        _captives.SetPressedNoSignal(_takesCaptives);
        _captives.Text = L.F($"{(_takesCaptives ? "[x]" : "[  ]")} Take {(captives == 1 ? L.T("one captive") : L.F($"{captives} captives"))} along");
        IReadOnlyList<Goods> loot = game.GetLoot(campaign);
        _loot.Text = L.F($"Loot when plundering:\n{Texts.List(loot)}\nReputation: {GameState.PlunderReputation:F0}");
        ResetSize();
    }

    private void ToggleCaptives()
    {
        _takesCaptives = !_takesCaptives;
        if (_game is not null) ShowState(_game, _campaign);
    }
}
