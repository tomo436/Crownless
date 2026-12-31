using System;
using System.Collections.Generic;
using System.Linq;
using Crownless.Simulation;
using Crownless.Simulation.Combat;
using Crownless.Simulation.Neighbors;
using Crownless.Simulation.Realms;
using Crownless.Simulation.Recruiting;
using Crownless.Simulation.Trade;
using Crownless.Simulation.Victory;
using Crownless.Simulation.World;
using Godot;

namespace Crownless;

/// <summary>Lists goals, squads, caravans, wild animals, bandits, strangers nearby and open promises.</summary>
public partial class NoticePanel : PanelContainer
{
    private const int MaxPromises = 5;
    private const int GoalResidents = 10;

    /// <summary>Room for the margin of the panel and the distance to the edge of the screen.</summary>
    private const float Border = 44;

    private readonly ScrollContainer _scroll = new() { Name = "ScrollContainer", HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
    private VBoxContainer _rows = null!;

    private readonly VBoxContainer _strangerButtons = new();
    private readonly Dictionary<int, Button> _buttons = [];
    private readonly Dictionary<AnimalKind, Button> _animals = [];
    private readonly VBoxContainer _squadButtons = new();
    private readonly Dictionary<int, Button> _squads = [];
    private Button _messenger = null!, _plea = null!;
    private int _pleaId;
    private Button _envoy = null!, _army = null!, _march = null!, _war = null!, _settlers = null!;
    private Button _raiders = null!, _camp = null!, _merchant = null!, _ours = null!, _captives = null!, _realm = null!, _lord = null!;
    private Button _fire = null!, _sick = null!;
    private Label _weather = null!;
    private int _fireId;
    private int _merchantId;
    private readonly VBoxContainer _caravanButtons = new();
    private readonly Dictionary<int, Button> _caravans = [];
    private Button _victory = null!;
    private Label _goals = null!, _strangerTitle = null!, _promises = null!;

    public event Action<int>? StrangerChosen;
    public event Action<AnimalKind>? AnimalChosen;
    public event Action<int>? SquadChosen;
    public event Action? RaiderChosen;
    public event Action? CampChosen;
    public event Action<int>? MerchantChosen;
    public event Action<int>? CaravanChosen;

    /// <summary>A burning building.</summary>
    public event Action<int>? FireChosen;

    /// <summary>Someone who is ill.</summary>
    public event Action? SickChosen;

    /// <summary>The goals of the whole game.</summary>
    public event Action? VictoryChosen;

    public event Action? RealmChosen;
    public event Action? LordChosen;
    public event Action? EnvoyChosen;
    public event Action? MessengerChosen;

    /// <summary>The ally who needs help.</summary>
    public event Action<int>? PleaChosen;
    public event Action? ArmyChosen;

    /// <summary>The vassal an army is marching against.</summary>
    public event Action? MarchChosen;

    /// <summary>A war between two foreign kingdoms.</summary>
    public event Action? WarChosen;

    /// <summary>Your settlers on the road.</summary>
    public event Action? SettlersChosen;

    /// <summary>True for our people in foreign villages, otherwise captives held by us.</summary>
    public event Action<bool>? CaptivesChosen;

    public override void _Ready()
    {
        VBoxContainer rows = _rows = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        // At the end of the list the mouse wheel should not suddenly zoom the map.
        MouseForcePassScrollEvents = false;
        Ui.AddRows(this).AddChild(_scroll);
        _scroll.AddChild(rows);
        _fire = AddDanger(rows);
        _fire.Pressed += () => FireChosen?.Invoke(_fireId);
        _sick = AddDanger(rows);
        _sick.Pressed += () => SickChosen?.Invoke();
        _weather = Ui.AddLabel(rows);
        _weather.AddThemeColorOverride("font_color", Ui.DangerColor);
        _victory = Ui.AddButton(rows, "");
        _victory.TooltipText = L.T("How to win the game, and how far you are (G)");
        _victory.Pressed += () => VictoryChosen?.Invoke();
        _goals = Ui.AddLabel(rows);
        _realm = Ui.AddButton(rows, "");
        _realm.Pressed += () => RealmChosen?.Invoke();
        _lord = Ui.AddButton(rows, "");
        _lord.Pressed += () => LordChosen?.Invoke();
        _envoy = AddDanger(rows);
        _envoy.Pressed += () => EnvoyChosen?.Invoke();
        _messenger = Ui.AddButton(rows, "");
        _messenger.AddThemeColorOverride("font_color", Colors.Gold);
        _messenger.Pressed += () => MessengerChosen?.Invoke();
        _plea = AddDanger(rows);
        _plea.Pressed += () => PleaChosen?.Invoke(_pleaId);
        _army = AddDanger(rows);
        _army.Pressed += () => ArmyChosen?.Invoke();
        _march = AddDanger(rows);
        _march.Pressed += () => MarchChosen?.Invoke();
        _war = Ui.AddButton(rows, "");
        _war.Pressed += () => WarChosen?.Invoke();
        _settlers = Ui.AddButton(rows, "");
        _settlers.Pressed += () => SettlersChosen?.Invoke();
        rows.AddChild(_squadButtons);
        foreach (AnimalKind kind in Enum.GetValues<AnimalKind>())
        {
            Button button = AddDanger(rows);
            button.Pressed += () => AnimalChosen?.Invoke(kind);
            _animals[kind] = button;
        }
        _raiders = AddDanger(rows);
        _raiders.Pressed += () => RaiderChosen?.Invoke();
        _camp = AddDanger(rows);
        _camp.Pressed += () => CampChosen?.Invoke();
        _ours = AddDanger(rows);
        _ours.Pressed += () => CaptivesChosen?.Invoke(true);
        _captives = Ui.AddButton(rows, "");
        _captives.Pressed += () => CaptivesChosen?.Invoke(false);
        _merchant = Ui.AddButton(rows, "");
        _merchant.AddThemeColorOverride("font_color", Colors.Gold);
        _merchant.Pressed += () => MerchantChosen?.Invoke(_merchantId);
        rows.AddChild(_caravanButtons);
        _strangerTitle = Ui.AddLabel(rows);
        _strangerTitle.Text = L.T("Strangers nearby");
        rows.AddChild(_strangerButtons);
        _promises = Ui.AddLabel(rows);
        // Also while paused, because nothing is refreshed then.
        GetViewport().SizeChanged += FitHeight;
    }

    public override void _ExitTree() => GetViewport().SizeChanged -= FitHeight;

    public void ShowState(GameState game)
    {
        List<Stranger> strangers = game.Strangers.Where(s => s is { IsOpenToTalk: true, IsLeaving: false }).ToList();
        foreach (int id in _buttons.Keys.Except(strangers.Select(s => s.Id)).ToList())
        {
            _strangerButtons.RemoveChild(_buttons[id]);
            _buttons[id].QueueFree();
            _buttons.Remove(id);
        }
        foreach (Stranger stranger in strangers)
        {
            if (!_buttons.TryGetValue(stranger.Id, out Button? button)) button = AddStranger(stranger.Id);
            button.Text = L.F($"{stranger.Person.Name}, {Texts.Days(game.Date.DaysUntil(stranger.LeavesTick))} left");
        }

        foreach ((AnimalKind kind, Button button) in _animals)
        {
            int count = game.Animals.Count(a => a.Kind == kind);
            button.Visible = count > 0;
            button.Text = kind == AnimalKind.Bear ? L.T("Bear in the forest") : L.F($"Wolves near the village: {count}");
        }

        int raiders = game.Bandits.Count(b => b.State == BanditState.Raiding), thieves = game.Bandits.Count(b => b.Carrying is not null && b.CaravanId == 0);
        _raiders.Visible = raiders + thieves > 0;
        _raiders.Text = raiders > 0 ? L.F($"Raid! Bandits: {raiders}") : L.F($"Bandits with loot: {thieves}");
        _camp.Visible = game.Camp is not null;
        _camp.Text = game.Camp is { IsDemanding: true } ? L.T("Bandit camp: messenger waiting") : L.T("Bandit camp");

        _merchant.Visible = game.Merchant is { IsTrading: true };
        if (game.Merchant is { } merchant)
        {
            _merchantId = merchant.Id;
            _merchant.Text = L.F($"{Texts.MerchantName(merchant.Person.IsFemale)} by the fire, {Texts.Days(game.Date.DaysUntil(merchant.LeavesTick))} left");
        }

        ShowDisasters(game);
        ShowKingdoms(game);
        ShowSquads(game);
        ShowCaravans(game);
        Captive[] ours = game.Captives.Where(c => c.IsOurs).ToArray();
        _ours.Visible = ours.Length > 0;
        if (ours.Length > 0) _ours.Text = L.F($"Our people held captive: {ours.Length}, {Texts.Days(game.Date.DaysUntil(ours.Min(c => c.EndTick)))} left");
        int others = game.Captives.Count - ours.Length;
        _captives.Visible = others > 0;
        _captives.Text = L.F($"Captives from villages: {others}");

        _realm.Visible = game.Realm is not null;
        if (game.Realm is { } realm)
        {
            _realm.Text = L.F($"Realm of {realm.Name}, vassals: {game.Vassals.Count()}");
            _realm.AddThemeColorOverride("font_color", Ui.RealmColors[realm.Color].Lightened(0.35f));
        }

        List<string> goals = GetGoals(game);
        _goals.Visible = goals.Count > 0;
        _goals.Text = L.T("Next steps\n") + string.Join("\n", goals);
        int reached = game.Chronicle.Triumphs.Count;
        _victory.Text = reached == 0 ? L.T("Goals") : L.F($"Goals: {reached} of {Enum.GetValues<VictoryGoal>().Length} reached");
        _strangerTitle.Visible = strangers.Count > 0;
        _promises.Visible = game.Promises.Count > 0;
        _promises.Text = DescribePromises(game);
        Visible = true;
        FitHeight();
    }

    /// <summary>With many squads the list is taller than the window, so it can be scrolled with the mouse wheel.</summary>
    private void FitHeight()
    {
        _scroll.CustomMinimumSize = new Vector2(0, Math.Min(_rows.GetCombinedMinimumSize().Y, GetViewportRect().Size.Y - Border));
        ResetSize();
    }

    private void ShowDisasters(GameState game)
    {
        List<Structure> burning = game.Map.Structures.Where(s => s.IsBurning).ToList();
        _fire.Visible = burning.Count > 0;
        if (burning.Count > 0)
        {
            _fireId = burning[0].Id;
            _fire.Text = burning.Count == 1 ? L.F($"Fire: {Texts.Name(burning[0].Kind)}") : L.F($"Fire! Burning buildings: {burning.Count}");
        }
        int sick = game.Residents.Count(r => r.IsSick);
        _sick.Visible = sick > 0;
        _sick.Text = L.F($"Illness in the village: {Texts.People(sick)}");
        _weather.Text = game.IsStorm ? L.T("Snowstorm: twice as cold") : game.IsDrought ? L.T("Drought: fields need a well") : "";
        _weather.Visible = _weather.Text.Length > 0;
    }

    /// <summary>Envoys and armies of foreign kingdoms.</summary>
    private void ShowKingdoms(GameState game)
    {
        _lord.Visible = game.Lord is not null;
        if (game.Lord is { } lord && game.FindKingdom(lord.KingdomId) is { } kingdom)
        {
            _lord.Text = L.F($"Vassal of {game.FindNeighbor(lord.KingdomId)!.Name}, tribute in {Texts.InDays(game.DaysUntilTribute)}");
            _lord.AddThemeColorOverride("font_color", Ui.KingdomColors[kingdom.Color].Lightened(0.35f));
        }
        _envoy.Visible = game.Envoy is { IsWaiting: true };
        if (game.Envoy is { IsWaiting: true } envoy) _envoy.Text = L.F($"Envoy from {game.FindNeighbor(envoy.KingdomId)!.Name} waiting, {Texts.Days(game.Date.DaysUntil(envoy.LeavesTick))} left");
        _messenger.Visible = game.Messenger is { IsWaiting: true };
        if (game.Messenger is { IsWaiting: true } messenger) _messenger.Text = L.F($"Messenger from {game.FindNeighbor(messenger.VillageId)!.Name} waiting, {Texts.Days(game.Date.DaysUntil(messenger.LeavesTick))} left");
        _plea.Visible = game.Plea is { State: not PleaState.Asked };
        if (game.Plea is { } plea)
        {
            _pleaId = plea.VillageId;
            string ally = game.FindNeighbor(plea.VillageId)!.Name;
            _plea.Text = plea.State == PleaState.Promised ? L.F($"Help promised: {ally}, attack in {Texts.InDays(game.GetDaysLeft(plea))}") : L.F($"Your ally {ally}: attack in {Texts.InDays(game.GetDaysLeft(plea))}");
        }
        _army.Visible = game.Invasion is { State: not InvasionState.Returning };
        if (game.Invasion is { } army)
        {
            string from = game.FindNeighbor(army.KingdomId)!.Name;
            int count = army.State == InvasionState.Preparing ? army.Size : game.Invaders.Count(i => i.State == DefenderState.Standing);
            _army.Text = army.State == InvasionState.Attacking ? L.F($"Army from {from} attacking: {count}") : L.F($"Army from {from}: {count}, about {Texts.Days(game.DaysUntilInvasion)} away");
        }
        Kingdom? marching = game.Kingdoms.FirstOrDefault(k => k.March is { IsWar: false, IsReturning: false });
        _march.Visible = marching is not null;
        if (marching is { March: { } march }) _march.Text = L.F($"Army against {game.FindNeighbor(march.VillageId)!.Name}, {Texts.Days(game.GetDaysLeft(march))} left");
        Settlers? settlers = game.Settlers.FirstOrDefault(s => s.AreYours);
        _settlers.Visible = settlers is not null;
        if (settlers is not null) _settlers.Text = L.F($"Your settlers, arrival in about {Texts.InDays(game.GetDaysLeft(settlers))}");
        _war.Visible = game.Wars.Count > 0;
        if (game.Wars.FirstOrDefault() is { } war) _war.Text = L.F($"War: {game.FindNeighbor(war.Attacker.KingdomId)!.Name} against {game.FindNeighbor(war.Defender.KingdomId)!.Name}");
    }

    private static Button AddDanger(Container parent)
    {
        Button button = Ui.AddButton(parent, "");
        button.AddThemeColorOverride("font_color", Ui.DangerColor);
        return button;
    }

    private void ShowSquads(GameState game)
    {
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
                button.Pressed += () => SquadChosen?.Invoke(squad.Id);
                _squads[squad.Id] = button;
            }
            button.Text = $"{Texts.Name(squad)} ({game.GetMembers(squad).Count()}): {Texts.Describe(game, squad)}";
        }
    }

    private void ShowCaravans(GameState game)
    {
        foreach (int id in _caravans.Keys.Except(game.Caravans.Select(c => c.Id)).ToList())
        {
            _caravanButtons.RemoveChild(_caravans[id]);
            _caravans[id].QueueFree();
            _caravans.Remove(id);
        }
        foreach (Caravan caravan in game.Caravans)
        {
            if (!_caravans.TryGetValue(caravan.Id, out Button? button))
            {
                button = Ui.AddButton(_caravanButtons, "");
                button.Pressed += () => CaravanChosen?.Invoke(caravan.Id);
                _caravans[caravan.Id] = button;
            }
            button.Text = L.F($"Caravan {game.FindNeighbor(caravan.Plan.NeighborId)?.Name}: {Texts.Describe(caravan)}");
            if (caravan.IsUnderAttack) button.AddThemeColorOverride("font_color", Ui.DangerColor);
            else button.RemoveThemeColorOverride("font_color");
        }
    }

    /// <summary>Only what is still open. A successor is missing again as soon as they take over or die.</summary>
    private static List<string> GetGoals(GameState game)
    {
        var goals = new List<string>();
        if (game.Successor is null) goals.Add(L.T("Appoint a successor (click a resident)"));
        else if (game is { IsDynastySafe: false, Leader.SpouseId: 0 }) goals.Add(L.T("Let your leader marry (click a resident)"));
        if (game.Chronicle.MostResidents < GoalResidents) goals.Add(L.F($"Grow to {GoalResidents} residents"));
        if (game.Date.Year == 1) goals.Add(L.T("Survive the first winter"));
        return goals;
    }

    private Button AddStranger(int id)
    {
        Button button = Ui.AddButton(_strangerButtons, "");
        button.Pressed += () => StrangerChosen?.Invoke(id);
        return _buttons[id] = button;
    }

    private static string DescribePromises(GameState game)
    {
        IEnumerable<string> lines = game.Promises.OrderBy(p => p.DueTick).Take(MaxPromises).Select(p =>
            L.F($"{game.Residents.FirstOrDefault(r => r.Id == p.ResidentId)?.Name}: {Texts.Name(p.Wish)}, {Texts.Days(game.Date.DaysUntil(p.DueTick))} left"));
        int more = game.Promises.Count - MaxPromises;
        return L.T("Open promises\n") + string.Join("\n", lines) + (more > 0 ? L.F($"\nand {more} more") : "");
    }
}
