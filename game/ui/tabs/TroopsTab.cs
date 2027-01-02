using System;
using System.Collections.Generic;
using System.Linq;
using Crownless.Simulation;
using Crownless.Simulation.Combat;
using Crownless.Simulation.People;
using Godot;

namespace Crownless;

/// <summary>All squads, and the captives held in your village.</summary>
public partial class TroopsTab : PanelContainer
{
    /// <summary>Space for everything else in this window, and the least that the list gets.</summary>
    private const float Rest = 110, LeastHeight = 24;

    private readonly ScrollContainer _scroll = new() { Name = "ScrollContainer", HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
    private readonly VBoxContainer _squadButtons = new() { SizeFlagsHorizontal = SizeFlags.ExpandFill };
    private readonly Dictionary<int, Button> _squads = [];
    private Label _summary = null!;
    private Button _captives = null!;

    public event Action<int>? SquadChosen;
    public event Action? CaptivesChosen;

    public override void _Ready()
    {
        VBoxContainer rows = Ui.AddRows(this);
        Ui.AddTitle(rows, L.T("Your troops"));
        _summary = Ui.AddLabel(rows);
        _summary.CustomMinimumSize = new Vector2(Ui.TabWidth, 0);
        rows.AddChild(_scroll);
        _scroll.AddChild(_squadButtons);
        _captives = Ui.AddButton(rows, "");
        _captives.Pressed += () => CaptivesChosen?.Invoke();
        // Also while paused, because nothing is refreshed then.
        GetViewport().SizeChanged += FitHeight;
    }

    public override void _ExitTree() => GetViewport().SizeChanged -= FitHeight;

    /// <summary>With many squads the list would be taller than the window, so it can be scrolled with the mouse wheel.</summary>
    private void FitHeight()
    {
        float space = Math.Max(LeastHeight, GetViewportRect().Size.Y - Ui.TopSpace - Ui.TabSpace - Rest);
        _scroll.CustomMinimumSize = new Vector2(0, Math.Min(_squadButtons.GetCombinedMinimumSize().Y, space));
        ResetSize();
    }

    public void ShowState(GameState game)
    {
        if (!Visible) return;
        _summary.Text = L.F($"Soldiers: {game.Residents.Count(r => r.Soldier != SoldierKind.None)}   Squads: {game.Squads.Count}")
            + (game.Squads.Count > 0 ? "" : "\n" + L.T("The alarm (M) calls everyone who can fight.\nA barracks trains soldiers who are always ready."));
        foreach (int id in _squads.Keys.Except(game.Squads.Select(s => s.Id)).ToList())
        {
            _squadButtons.RemoveChild(_squads[id]);
            _squads[id].QueueFree();
            _squads.Remove(id);
        }
        foreach (Squad squad in game.Squads)
        {
            if (!_squads.TryGetValue(squad.Id, out Button? button))
            {
                button = Ui.AddButton(_squadButtons, "");
                button.Alignment = HorizontalAlignment.Left;
                button.Icon = Icons.Get(Symbol.Shield);
                button.Pressed += () => SquadChosen?.Invoke(squad.Id);
                _squads[squad.Id] = button;
            }
            button.Text = $"{Texts.Name(squad)} ({game.GetMembers(squad).Count()}): {Texts.Describe(game, squad)}";
        }
        int captives = game.Captives.Count(c => !c.IsOurs);
        _captives.Visible = captives > 0;
        _captives.Text = L.F($"Captives from villages: {captives}");
        FitHeight();
    }
}
