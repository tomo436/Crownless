using System;
using Crownless.Simulation;
using Crownless.Simulation.Combat;
using Crownless.Simulation.People;
using Godot;

namespace Crownless;

/// <summary>Shows the selected animal or bandit and lets the leader attack.</summary>
public partial class EnemyPanel : PanelContainer
{
    private Label _name = null!, _details = null!;
    private Button _attack = null!;

    public event Action? AttackChosen;

    public override void _Ready()
    {
        VBoxContainer rows = Ui.AddRows(this);
        _name = Ui.AddTitle(rows);
        _details = Ui.AddLabel(rows);
        _attack = Ui.AddButton(rows, "");
        _attack.Pressed += () => AttackChosen?.Invoke();
        Visible = false;
    }

    public void ShowEnemy(GameState game, Enemy? enemy)
    {
        Visible = enemy is not null;
        if (enemy is null) return;

        _name.Text = Texts.Name(enemy);
        _details.Text = L.F($"{Texts.Description(enemy)}\n{Texts.DescribeState(enemy)}\nHealth: {enemy.Health:F0} of {enemy.MaxHealth:F0}");
        _attack.Text = Texts.LetLeaderAttack(game);
        // The journey to a foreign village takes days, by then any battle is over.
        _attack.Visible = enemy is not Defender { IsInvader: false } defender || (game.Leader is { } nearby && game.FindNeighbor(defender.NeighborId)!.Contains(nearby.Tile));
        _attack.Disabled = game.Leader is { Activity: Activity.FollowingAttackOrder } leader && leader.TargetId == enemy.Id;
        ResetSize();
    }
}
