using System;
using System.Linq;
using Crownless.Simulation;
using Crownless.Simulation.Neighbors;
using Crownless.Simulation.Realms;
using Crownless.Simulation.World;
using Godot;

namespace Crownless;

/// <summary>Shows the selected army of a foreign kingdom or a group of settlers on the road.</summary>
public partial class ColumnPanel : PanelContainer
{
    private Label _name = null!, _details = null!;
    private TilePos _target;

    /// <summary>The place the column is walking to.</summary>
    public event Action<TilePos>? TargetChosen;

    public override void _Ready()
    {
        VBoxContainer rows = Ui.AddRows(this);
        _name = Ui.AddTitle(rows);
        _details = Ui.AddLabel(rows);
        Ui.AddButton(rows, L.T("Show destination")).Pressed += () => TargetChosen?.Invoke(_target);
        Visible = false;
    }

    public void ShowColumn(GameState game, Column? column)
    {
        Visible = column is not null && game.Columns.Contains(column);
        if (!Visible) return;
        if (column is March march) ShowMarch(game, march);
        else if (column is Settlers settlers) ShowSettlers(game, settlers);
        ResetSize();
    }

    private void ShowMarch(GameState game, March march)
    {
        Neighbor target = game.FindNeighbor(march.VillageId)!;
        _target = target.Center;
        _name.Text = L.F($"Army from {game.FindNeighbor(game.Kingdoms.First(k => k.March == march).CapitalId)!.Name}");
        _details.Text = L.F($"Size: {Texts.People(march.Size)}\n")
            + (march.IsReturning ? L.F($"On the way home from {target.Name},\narrival in about {Texts.InDays(game.GetDaysLeft(march))}")
            : L.F($"Marching against {target.Name},\narrival in about {Texts.InDays(game.GetDaysLeft(march))}"))
            + "\n" + (march.IsWar ? L.T("It leaves you alone.") : target.Alliance is not null ? L.T("The village is your ally.") : L.T("The village is your vassal."));
    }

    private void ShowSettlers(GameState game, Settlers settlers)
    {
        _target = settlers.Center;
        _name.Text = settlers.AreYours ? L.T("Your settlers") : L.F($"Settlers from {game.FindNeighbor(settlers.HomeId)!.Name}");
        string days = Texts.InDays(game.GetDaysLeft(settlers));
        _details.Text = L.F($"Size: {Texts.People(settlers.Count)}\n")
            + (game.FindNeighbor(settlers.RuinId) is { } ruin ? L.F($"They are going to settle in {ruin.Name},\narrival in about {days}") : L.F($"They are going to found a new village,\narrival in about {days}"));
    }
}
