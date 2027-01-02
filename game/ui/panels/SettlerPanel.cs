using System;
using Crownless.Simulation;
using Crownless.Simulation.Neighbors;
using Godot;

namespace Crownless;

/// <summary>Plans a daughter village: how many people go, and is there enough for them?</summary>
public partial class SettlerPanel : PanelContainer
{
    private Label _title = null!, _way = null!, _people = null!, _supplies = null!, _problem = null!;
    private Button _fewer = null!, _more = null!, _send = null!;
    private int _count = Settlers.MinCount;

    /// <summary>Number of people who go.</summary>
    public event Action<int>? SendChosen;
    public event Action? CloseChosen;
    public event Action? Changed;

    public override void _Ready()
    {
        VBoxContainer rows = Ui.AddRows(this);
        _title = Ui.AddTitle(rows);
        _way = Ui.AddLabel(rows);
        var count = new HBoxContainer();
        rows.AddChild(count);
        _fewer = AddStep(count, "-", -1);
        _people = Ui.AddLabel(count);
        _more = AddStep(count, "+", 1);
        _supplies = Ui.AddLabel(rows);
        _problem = Ui.AddLabel(rows);
        _problem.AddThemeColorOverride("font_color", Ui.DangerColor);
        var orders = new HBoxContainer();
        rows.AddChild(orders);
        _send = Ui.AddButton(orders, L.T("Send settlers"));
        _send.TooltipText = L.T("They leave your village for good.\nPeople without a job go first, soldiers stay.");
        _send.Pressed += () => SendChosen?.Invoke(_count);
        Button close = Ui.AddButton(orders, L.T("Cancel"));
        close.Pressed += () => CloseChosen?.Invoke();
        _send.SizeFlagsHorizontal = close.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        Visible = false;
    }

    /// <param name="plan">Where they go, or null if the panel is closed.</param>
    public void ShowPlan(GameState game, SettlementPlan? plan)
    {
        Visible = plan is not null;
        if (plan is null) return;
        _title.Text = game.FindNeighbor(plan.RuinId) is { } ruin ? L.F($"Resettle {ruin.Name}") : L.T("Found a village");
        _way.Text = L.F($"{Texts.Describe(game.Map.GetBiome(plan.Center))}, {Texts.Days(plan.Days)} of travel\nRoom for {plan.Plots.Count} houses\n\nThe new village leads itself and is your vassal.\nAt first it is weak and needs protection.\n");
        _people.Text = L.F($"{_count} of {game.Villagers} people are going");
        _fewer.Disabled = _count <= Settlers.MinCount;
        _more.Disabled = _count >= Settlers.MaxCount;
        _supplies.Text = L.F($"They take with them:\n{Texts.List(game.GetSettlerSupplies(plan, _count))}");
        SettleProblem problem = game.CheckSettlers(plan, _count);
        _problem.Text = Texts.Describe(problem);
        _problem.Visible = _problem.Text.Length > 0;
        _send.Disabled = problem != SettleProblem.None;
        ResetSize();
    }

    private Button AddStep(Container parent, string text, int change)
    {
        Button button = Ui.AddButton(parent, text);
        button.CustomMinimumSize = new Vector2(32, 0);
        button.Pressed += () =>
        {
            _count = Math.Clamp(_count + change, Settlers.MinCount, Settlers.MaxCount);
            Changed?.Invoke();
        };
        return button;
    }
}
