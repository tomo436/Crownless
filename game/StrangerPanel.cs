using System;
using System.Linq;
using Crownless.Simulation;
using Crownless.Simulation.Recruiting;
using Godot;

namespace Crownless;

/// <summary>Shows the selected stranger and sends the leader to them.</summary>
public partial class StrangerPanel : PanelContainer
{
    private Label _name = null!, _details = null!, _wish = null!;
    private Button _talk = null!;

    public event Action? TalkChosen;

    public override void _Ready()
    {
        VBoxContainer rows = Ui.AddRows(this);
        _name = Ui.AddTitle(rows);
        _details = Ui.AddLabel(rows);
        _wish = Ui.AddLabel(rows);
        _talk = Ui.AddButton(rows, "");
        _talk.Pressed += () => TalkChosen?.Invoke();
        Visible = false;
    }

    public void ShowStranger(GameState game, Stranger? stranger)
    {
        Visible = stranger is not null;
        if (stranger is null) return;

        _name.Text = stranger.Person.Name;
        _talk.Text = game.Leader is { IsFemale: true } ? L.T("Send leader there", "female") : L.T("Send leader there");
        _details.Text = L.F($"{Texts.Name(stranger.Kind, stranger.Person.IsFemale)}, aged {stranger.Person.AgeAt(game.Date)}\n")
            + (stranger.IsLeaving ? L.T("Moving on") : L.F($"Stays for another {Texts.Days(game.Date.DaysUntil(stranger.LeavesTick))}"));
        _wish.Text = stranger.IsWishKnown
            ? L.F($"Wishes for: {Texts.Name(stranger.Wish)}\nTraits: {string.Join(", ", stranger.Person.Traits.Select(Texts.Name))}")
            : L.T("Wish: still unknown");
        _talk.Visible = stranger.IsOpenToTalk;
        _talk.Disabled = game.TalkPartner == stranger;
        ResetSize();
    }
}
