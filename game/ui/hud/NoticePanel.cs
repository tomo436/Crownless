using System;
using System.Collections.Generic;
using System.Linq;
using Crownless.Simulation;
using Crownless.Simulation.Combat;
using Crownless.Simulation.Neighbors;
using Crownless.Simulation.Realms;
using Crownless.Simulation.Recruiting;
using Crownless.Simulation.Trade;
using Crownless.Simulation.World;
using Godot;

namespace Crownless;

/// <summary>Lists only what needs an answer soon: dangers, visitors and strangers nearby. Hidden while all is quiet.</summary>
public partial class NoticePanel : PanelContainer
{
    /// <summary>Room for the frame of the panel.</summary>
    private const float Border = 36;

    /// <summary>With less space than this nothing useful would be left.</summary>
    private const float LeastSpace = 90;

    private readonly ScrollContainer _scroll = new() { Name = "ScrollContainer", HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
    private VBoxContainer _rows = null!;

    private readonly VBoxContainer _strangerButtons = new();
    private readonly Dictionary<int, Button> _buttons = [];
    private readonly Dictionary<AnimalKind, Button> _animals = [];
    private Button _messenger = null!, _plea = null!;
    private int _pleaId;
    private Button _envoy = null!, _army = null!, _march = null!;
    private Button _raiders = null!, _camp = null!, _merchant = null!, _ours = null!, _caravan = null!;
    private Button _fire = null!, _sick = null!;
    private Label _weather = null!;
    private int _fireId;
    private int _merchantId, _caravanId;
    private Label _strangerTitle = null!;
    private bool _hasNews;

    public event Action<int>? StrangerChosen;
    public event Action<AnimalKind>? AnimalChosen;
    public event Action? RaiderChosen;
    public event Action? CampChosen;
    public event Action<int>? MerchantChosen;

    /// <summary>A caravan under attack.</summary>
    public event Action<int>? CaravanChosen;

    /// <summary>A burning building.</summary>
    public event Action<int>? FireChosen;

    /// <summary>Someone who is ill.</summary>
    public event Action? SickChosen;

    public event Action? EnvoyChosen;
    public event Action? MessengerChosen;

    /// <summary>The ally who needs help.</summary>
    public event Action<int>? PleaChosen;
    public event Action? ArmyChosen;

    /// <summary>The vassal an army is marching against.</summary>
    public event Action? MarchChosen;

    /// <summary>Our people held in foreign villages.</summary>
    public event Action? CaptivesChosen;

    public override void _Ready()
    {
        VBoxContainer rows = _rows = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        Ui.AddRows(this).AddChild(_scroll);
        _scroll.AddChild(rows);
        _fire = AddDanger(rows);
        _fire.Pressed += () => FireChosen?.Invoke(_fireId);
        _sick = AddDanger(rows);
        _sick.Pressed += () => SickChosen?.Invoke();
        _weather = Ui.AddLabel(rows);
        _weather.AddThemeColorOverride("font_color", Ui.DangerColor);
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
        _ours.Pressed += () => CaptivesChosen?.Invoke();
        _caravan = AddDanger(rows);
        _caravan.Pressed += () => CaravanChosen?.Invoke(_caravanId);
        _merchant = Ui.AddButton(rows, "");
        _merchant.AddThemeColorOverride("font_color", Colors.Gold);
        _merchant.Pressed += () => MerchantChosen?.Invoke(_merchantId);
        _strangerTitle = Ui.AddLabel(rows);
        _strangerTitle.Text = L.T("Strangers nearby");
        rows.AddChild(_strangerButtons);
    }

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
        Caravan? attacked = game.Caravans.FirstOrDefault(c => c.IsUnderAttack);
        _caravan.Visible = attacked is not null;
        if (attacked is not null)
        {
            _caravanId = attacked.Id;
            _caravan.Text = L.F($"Caravan {game.FindNeighbor(attacked.Plan.NeighborId)?.Name}: {Texts.Describe(attacked)}");
        }
        Captive[] ours = game.Captives.Where(c => c.IsOurs).ToArray();
        _ours.Visible = ours.Length > 0;
        if (ours.Length > 0) _ours.Text = L.F($"Our people held captive: {ours.Length}, {Texts.Days(game.Date.DaysUntil(ours.Min(c => c.EndTick)))} left");
        _strangerTitle.Visible = strangers.Count > 0;
        _hasNews = _rows.GetChildren().OfType<Control>().Any(c => c.Visible && c != _strangerButtons);
    }

    /// <summary>Makes do with the space that the panel above leaves. The rest can be scrolled with the mouse wheel.</summary>
    public void FitHeight(float space)
    {
        Visible = _hasNews && space >= LeastSpace;
        if (!Visible) return;
        float height = Math.Min(_rows.GetCombinedMinimumSize().Y, space - Border);
        if (_scroll.CustomMinimumSize.Y == height) return;
        _scroll.CustomMinimumSize = new Vector2(0, height);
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
    }

    private static Button AddDanger(Container parent)
    {
        Button button = Ui.AddButton(parent, "");
        button.AddThemeColorOverride("font_color", Ui.DangerColor);
        return button;
    }

    private Button AddStranger(int id)
    {
        Button button = Ui.AddButton(_strangerButtons, "");
        button.Pressed += () => StrangerChosen?.Invoke(id);
        return _buttons[id] = button;
    }
}
