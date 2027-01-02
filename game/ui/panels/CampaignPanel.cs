using System;
using System.Collections.Generic;
using System.Linq;
using Crownless.Simulation;
using Crownless.Simulation.Combat;
using Crownless.Simulation.Neighbors;
using Godot;

namespace Crownless;

/// <summary>Plans a campaign to a foreign village: which squads come along, and are there enough provisions?</summary>
public partial class CampaignPanel : PanelContainer
{
    private readonly VBoxContainer _squadRows = new();
    private readonly Dictionary<int, Button> _squads = [];
    private readonly HashSet<int> _chosen = [];
    private Label _title = null!, _way = null!, _noSquads = null!, _summary = null!, _problem = null!;
    private Button _send = null!;
    private GameState? _game;
    private Neighbor? _target;

    public event Action<IReadOnlyCollection<int>>? SendChosen;
    public event Action? CloseChosen;

    public override void _Ready()
    {
        VBoxContainer rows = Ui.AddRows(this);
        _title = Ui.AddTitle(rows);
        _way = Ui.AddLabel(rows);
        Ui.AddLabel(rows).Text = L.T("Who marches?");
        rows.AddChild(_squadRows);
        _noSquads = Ui.AddLabel(rows);
        _noSquads.Text = L.T("No squad is free. M calls the militia,\nthe barracks train soldiers.");
        _summary = Ui.AddLabel(rows);
        _problem = Ui.AddLabel(rows);
        _problem.AddThemeColorOverride("font_color", Ui.DangerColor);
        var orders = new HBoxContainer();
        rows.AddChild(orders);
        _send = Ui.AddButton(orders, L.T("Set out"));
        _send.TooltipText = L.T("The squads gather at the storage and set out together.\nEveryone who goes is missing at work until they return.");
        _send.Pressed += () => SendChosen?.Invoke(_chosen.ToList());
        Button close = Ui.AddButton(orders, L.T("Cancel"));
        close.Pressed += () => CloseChosen?.Invoke();
        _send.SizeFlagsHorizontal = close.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        Visible = false;
    }

    /// <param name="target">The village to march to, or null if the panel is closed.</param>
    public void ShowState(GameState game, Neighbor? target)
    {
        // All free squads are selected when the panel opens.
        if (target is not null && _target is null) _chosen.UnionWith(GetFreeSquads(game).Select(s => s.Id));
        if (target is null) _chosen.Clear();
        _game = game;
        _target = target;
        Visible = target is not null;
        if (target is null) return;

        List<Squad> free = GetFreeSquads(game);
        _chosen.IntersectWith(free.Select(s => s.Id));
        ShowSquads(game, free);
        bool isVassal = target.Vassalage is not null;
        bool isNeeded = target.Alliance is not null && game.Plea?.VillageId == target.Id;
        _title.Text = isVassal || isNeeded ? L.F($"Squads for {target.Name}") : L.F($"Campaign to {target.Name}");
        _way.Text = isVassal ? L.F($"{Texts.Days(game.GetTravelDays(target))} of travel. They stay there even in winter,\nuntil you call them home. The village feeds them.")
            : isNeeded ? L.F($"{Texts.Days(game.GetTravelDays(target))} of travel, attack in about {Texts.InDays(game.GetDaysLeft(game.Plea!))}.\nThe village feeds them until the danger is over.") : L.F($"{Texts.Days(game.GetTravelDays(target))} of travel, then up to {Texts.Days(Campaign.DaysOfStay)} at the village\nDefenders: about {target.Fighters}, {DescribeWeapons(target)}");
        _noSquads.Visible = free.Count == 0;
        int people = free.Where(s => _chosen.Contains(s.Id)).Sum(s => game.GetMembers(s).Count());
        _summary.Text = L.F($"{people} of {game.Residents.Count} are going.\nProvisions: {game.CountProvisions(target, _chosen)} of {game.Stock.Food} meals");
        CampaignProblem problem = game.CheckCampaign(target, _chosen);
        _problem.Text = Texts.Describe(problem);
        _problem.Visible = _problem.Text.Length > 0;
        _send.Disabled = problem != CampaignProblem.None;
        ResetSize();
    }

    private void ShowSquads(GameState game, List<Squad> free)
    {
        foreach (int id in _squads.Keys.Except(free.Select(s => s.Id)).ToList())
        {
            _squadRows.RemoveChild(_squads[id]);
            _squads[id].QueueFree();
            _squads.Remove(id);
        }
        foreach (Squad squad in free)
        {
            if (!_squads.TryGetValue(squad.Id, out Button? button))
            {
                int id = squad.Id;
                button = Ui.AddToggle(_squadRows, "");
                button.Pressed += () => Toggle(id);
                _squads[id] = button;
            }
            button.SetPressedNoSignal(_chosen.Contains(squad.Id));
            button.Text = L.F($"{(_chosen.Contains(squad.Id) ? "[x]" : "[  ]")} {Texts.Name(squad)}, {game.GetMembers(squad).Count()} people");
        }
    }

    private void Toggle(int squadId)
    {
        if (!_chosen.Remove(squadId)) _chosen.Add(squadId);
        if (_game is not null) ShowState(_game, _target);
    }

    private static string DescribeWeapons(Neighbor target) => target.LastVisit is { } visit
        ? L.F($"{visit.Stock[Simulation.Economy.Resource.Swords]} swords and {visit.Stock[Simulation.Economy.Resource.Bows]} bows on the last visit")
        : L.T("weapons unknown");

    /// <summary>Squads that can come along right now.</summary>
    private static List<Squad> GetFreeSquads(GameState game) => game.Squads.Where(s => s is { IsRouted: false, IsAway: false } && !game.IsGuest(s)).OrderBy(s => s.Id).ToList();
}
