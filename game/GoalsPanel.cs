using System;
using System.Collections.Generic;
using System.Linq;
using Crownless.Simulation;
using Crownless.Simulation.Time;
using Crownless.Simulation.Victory;
using Godot;

namespace Crownless;

/// <summary>The three goals of the game with the progress so far. Opens by itself when one of them is reached.</summary>
public partial class GoalsPanel : ColorRect
{
    private const float TextWidth = 460;

    private readonly Dictionary<VictoryGoal, (VBoxContainer Lines, Label Title, Label Progress)> _goals = [];
    private Label _title = null!, _praise = null!, _summary = null!;
    private Button _close = null!;
    private VictoryGoal? _reached;

    public event Action? CloseChosen;

    public override void _Ready()
    {
        VBoxContainer rows = Ui.AddOverlay(this);
        _title = Ui.AddTitle(rows);
        _praise = AddText(rows);
        foreach (VictoryGoal goal in Enum.GetValues<VictoryGoal>())
        {
            var lines = new VBoxContainer();
            rows.AddChild(lines);
            lines.AddChild(new HSeparator());
            Label title = Ui.AddLabel(lines);
            title.AddThemeFontSizeOverride("font_size", 18);
            _goals[goal] = (lines, title, AddText(lines));
        }
        rows.AddChild(new HSeparator());
        _summary = AddText(rows);
        _close = Ui.AddButton(rows, "");
        _close.Pressed += () => CloseChosen?.Invoke();
    }

    /// <param name="reached">The goal to celebrate, or null if the player only wants to look.</param>
    public void Open(GameState game, VictoryGoal? reached)
    {
        _reached = reached;
        Visible = true;
        ShowState(game);
    }

    public void ShowState(GameState game)
    {
        if (!Visible) return;
        _title.Text = _reached is null ? L.T("Your goals") : L.T("Victory!");
        _title.AddThemeColorOverride("font_color", _reached is null ? Colors.White : Colors.Gold);
        _praise.Text = _reached is { } done ? Texts.Praise(done) : L.T("Reach one of them to win. You may keep playing afterwards and go for the others.");
        VictoryProgress progress = game.GetProgress();
        foreach ((VictoryGoal goal, (VBoxContainer lines, Label title, Label text)) in _goals)
        {
            Triumph? triumph = game.Chronicle.Triumphs.FirstOrDefault(t => t.Goal == goal);
            title.Text = triumph is null ? Texts.Name(goal) : L.F($"{Texts.Name(goal)}: reached in year {new GameDate(triumph.Tick).Year}");
            title.AddThemeColorOverride("font_color", triumph is null ? Colors.White : Colors.Gold);
            // The moment belongs to the goal just reached, and there would be no room for everything.
            lines.Visible = _reached is null || goal == _reached;
            text.Text = Texts.DescribeProgress(goal, progress);
        }
        _summary.Visible = _reached is not null;
        _summary.Text = Texts.DescribeChronicle(game);
        _close.Text = _reached is null ? L.T("Close") : L.T("Keep playing");
    }

    private static Label AddText(Container rows)
    {
        Label label = Ui.AddLabel(rows);
        label.CustomMinimumSize = new Vector2(TextWidth, 0);
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        return label;
    }
}
