using System;
using System.Linq;
using Crownless.Simulation;
using Crownless.Simulation.Combat;
using Crownless.Simulation.Time;
using Godot;

namespace Crownless;

/// <summary>Shows the bandit camp: pay tribute, invite them to the village or attack.</summary>
public partial class CampPanel : PanelContainer
{
    private Label _details = null!, _demand = null!;
    private Button _pay = null!, _recruit = null!, _attack = null!;

    public event Action? PayChosen;
    public event Action? RecruitChosen;
    public event Action? AttackChosen;

    public override void _Ready()
    {
        VBoxContainer rows = Ui.AddRows(this);
        Ui.AddTitle(rows, L.T("Bandit camp"));
        _details = Ui.AddLabel(rows);
        _demand = Ui.AddLabel(rows);
        _demand.AddThemeColorOverride("font_color", Ui.DangerColor);
        _pay = Ui.AddButton(rows, L.T("Pay tribute"));
        _pay.TooltipText = L.T("The raid is called off. Next time they demand more.");
        _pay.Pressed += () => PayChosen?.Invoke();
        _recruit = Ui.AddButton(rows, "");
        _recruit.TooltipText = L.T("Two of them move to your village, the others leave.\nIf they refuse, they come sooner.");
        _recruit.Pressed += () => RecruitChosen?.Invoke();
        _attack = Ui.AddButton(rows, "");
        _attack.Pressed += () => AttackChosen?.Invoke();
        Visible = false;
    }

    public void ShowCamp(GameState game, BanditCamp? camp)
    {
        Visible = camp is not null;
        if (camp is null) return;

        Bandit[] bandits = game.Bandits.Where(b => b.CaravanId == 0).ToArray();
        int wounded = bandits.Count(b => b.Health < b.MaxHealth / 2);
        int away = bandits.Count(b => b.State != BanditState.Guarding);
        _details.Text = L.F($"Bandits: {bandits.Length}") + (away > 0 ? L.F($", {away} of them away") : "")
            + (wounded > 0 ? L.F($", {wounded} wounded") : "")
            + L.F($"\nLoot in the camp:\n{Texts.List(camp.Loot.Contents)}\n\n")
            + (camp.IsRaiding ? L.T("They are raiding your village!")
                : game.Date.Season == Season.Winter ? L.T("They stay in camp during winter.")
                : L.T("Send squads here with a right click\nto destroy the camp."));
        _demand.Visible = camp.IsDemanding;
        _demand.Text = L.F($"Their messenger demands:\n{Texts.List(camp.Demand)}\nOtherwise they come in {Texts.InDays(game.Date.DaysUntil(camp.NextRaidTick))}.");
        _pay.Visible = camp.IsDemanding;
        _pay.Disabled = !game.CanPayBandits;
        _recruit.Visible = camp.IsDemanding;
        _recruit.Disabled = game.BanditRecruitChance == 0;
        _recruit.Text = camp.HasRefused ? L.T("They do not want to join your village")
            : game.Reputation < GameState.BanditRecruitReputation ? L.F($"Invite to the village (from reputation {GameState.BanditRecruitReputation:F0})")
            : L.F($"Invite to the village ({game.BanditRecruitChance}%)");
        _attack.Text = Texts.LetLeaderAttack(game);
        ResetSize();
    }
}
