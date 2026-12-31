using System;
using Crownless.Simulation;
using Crownless.Simulation.Time;
using Godot;

namespace Crownless;

/// <summary>Summary after a defeat. Darkens the game and catches all clicks.</summary>
public partial class EndPanel : ColorRect
{
    private Label _cause = null!, _summary = null!;

    public event Action? LoadChosen;
    public event Action? NewGameChosen;

    /// <summary>What the last leader died of, empty if unknown.</summary>
    public string Cause { get; set; } = "";

    public override void _Ready()
    {
        VBoxContainer rows = Ui.AddOverlay(this);
        Ui.AddTitle(rows, L.T("Your village is lost"));
        _cause = Ui.AddLabel(rows);
        _summary = Ui.AddLabel(rows);
        var buttons = new HBoxContainer();
        rows.AddChild(buttons);
        Ui.AddButton(buttons, L.T("Load game")).Pressed += () => LoadChosen?.Invoke();
        Ui.AddButton(buttons, L.T("Start a new world")).Pressed += () => NewGameChosen?.Invoke();
    }

    public void ShowState(GameState game)
    {
        Visible = game.IsLost;
        if (!Visible) return;

        GameDate date = game.Date;
        _cause.Text = (Cause + L.T("\nThere is no successor.")).Trim()
            + (game.Residents.Count > 0 ? L.T(" Those still alive move away.") : "");
        _summary.Text = L.F($"End: year {date.Year}, {Texts.Name(date.Season)}, day {date.DayOfSeason}\n")
            + Texts.DescribeChronicle(game);
    }
}
