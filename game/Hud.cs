using System;
using System.Collections.Generic;
using System.Linq;
using Crownless.Simulation;
using Crownless.Simulation.Economy;
using Crownless.Simulation.Neighbors;
using Crownless.Simulation.Time;
using Crownless.Simulation.World;
using Godot;
using Resource = Crownless.Simulation.Economy.Resource;

namespace Crownless;

/// <summary>All displays at the edge of the screen: time, supplies, build menu, info panels and messages.</summary>
public partial class Hud : CanvasLayer
{
    private const double MessageSeconds = 3;
    private const int MaxMessages = 4;
    private const float MessageWidth = 480;

    /// <summary>Slightly right of the screen centre, because the panel on the left is wider.</summary>
    private const float MessageCenter = 80;

    /// <summary>How much narrower the space gets when the wide trade panel on the right is open.</summary>
    private const float TradePanelSpace = 95;

    private static string Help =>
        L.T("Space: pause   1 2 3: speed   WASD, right drag: move   Wheel: zoom   H: village   Esc: cancel, menu\n") +
        L.T("Click: inspect   Right click: send or attack   M: alarm   K: map   G: goals   N: new world\n") +
        L.T("B: build menu   Shift: build several   F5: save   F9: load");

    private static readonly Resource[][] SupplyLines =
    [
        [Resource.Wood, Resource.Coal, Resource.Stone, Resource.Iron, Resource.Gold],
        [Resource.Grain, Resource.Bread, Resource.Meat, Resource.Salt],
        [Resource.Tools, Resource.Swords, Resource.Bows, Resource.Wool, Resource.Clothes],
    ];

    private readonly ProgressBar _season = new();
    private readonly Label _message = Ui.CreateShadowLabel(20);
    private readonly Label _hint = Ui.CreateShadowLabel(18);
    private readonly Dictionary<GameSpeed, Button> _speedButtons = [];
    private Button _alarm = null!;
    private Label _date = null!, _supplies = null!, _warning = null!;
    private readonly List<(string Text, double TimeLeft)> _messages = [];
    private VBoxContainer _messageArea = null!;
    private readonly StormOverlay _storm = new();
    private VBoxContainer _left = null!;
    private Label _help = null!;

    public BuildPanel BuildPanel { get; } = new();
    public ResidentPanel ResidentPanel { get; } = new();
    public StrangerPanel StrangerPanel { get; } = new();
    public NoticePanel NoticePanel { get; } = new();
    public TalkPanel TalkPanel { get; } = new();
    public StructurePanel StructurePanel { get; } = new();
    public EnemyPanel EnemyPanel { get; } = new();
    public CampPanel CampPanel { get; } = new();
    public NeighborPanel NeighborPanel { get; } = new();
    public SquadPanel SquadPanel { get; } = new();
    public TradePanel TradePanel { get; } = new();
    public EndPanel EndPanel { get; } = new();
    public MapPanel MapPanel { get; } = new();
    public CaravanPanel CaravanPanel { get; } = new();
    public CampaignPanel CampaignPanel { get; } = new();
    public BattlePanel BattlePanel { get; } = new();
    public CaptivePanel CaptivePanel { get; } = new();
    public RealmPanel RealmPanel { get; } = new();
    public EnvoyPanel EnvoyPanel { get; } = new();
    public MessengerPanel MessengerPanel { get; } = new();
    public LordPanel LordPanel { get; } = new();
    public ColumnPanel ColumnPanel { get; } = new();
    public SettlerPanel SettlerPanel { get; } = new();
    public MenuPanel MenuPanel { get; } = new();
    public NewGamePanel NewGamePanel { get; } = new();
    public GoalsPanel GoalsPanel { get; } = new();

    public event Action<GameSpeed>? SpeedChosen;
    public event Action? AlarmChosen;
    public event Action? MapChosen;
    public event Action? SaveChosen;
    public event Action? LoadChosen;
    public event Action? MenuChosen;

    public override void _Ready()
    {
        // All texts are translated by L already.
        AutoTranslateMode = AutoTranslateModeEnum.Disabled;
        AddChild(_storm);
        // The panels on the left are stacked and move down when a warning appears at the top.
        _left = new VBoxContainer { Position = new Vector2(12, 12), MouseFilter = Control.MouseFilterEnum.Ignore };
        _left.AddChild(CreateStatusPanel());
        BuildPanel.SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin;
        _left.AddChild(BuildPanel);
        AddChild(_left);

        foreach (Control panel in new Control[] { ResidentPanel, StrangerPanel, StructurePanel, EnemyPanel, CampPanel, SquadPanel, TradePanel, NeighborPanel, CampaignPanel, BattlePanel, CaptivePanel, RealmPanel, EnvoyPanel, MessengerPanel, LordPanel, ColumnPanel, SettlerPanel })
        {
            AddChild(panel);
            Ui.PlaceTopRight(panel);
        }
        AddChild(NoticePanel);
        Ui.PlaceBottomRight(NoticePanel);
        AddChild(TalkPanel);
        Ui.PlaceBottomCenter(TalkPanel);

        AddChild(_messageArea = CreateMessageArea());

        _help = Ui.CreateShadowLabel();
        _help.Text = Help;
        _help.HorizontalAlignment = HorizontalAlignment.Left;
        _help.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomLeft);
        _help.GrowVertical = Control.GrowDirection.Begin;
        _help.OffsetLeft = 12;
        _help.OffsetBottom = -10;
        AddChild(_help);
        AddChild(CaravanPanel);
        AddChild(MapPanel);
        AddChild(GoalsPanel);
        AddChild(EndPanel);
        AddChild(MenuPanel);
        AddChild(NewGamePanel);
    }

    public override void _Process(double delta)
    {
        if (_messages.Count == 0) return;
        for (int i = 0; i < _messages.Count; i++) _messages[i] = (_messages[i].Text, _messages[i].TimeLeft - delta);
        _messages.RemoveAll(m => m.TimeLeft <= 0);
        UpdateMessages();
    }

    /// <summary>The main menu needs no displays about the village behind it.</summary>
    public bool IsTitle
    {
        set
        {
            _left.Visible = _help.Visible = _messageArea.Visible = !value;
            if (value) NoticePanel.Visible = EndPanel.Visible = false;
        }
    }

    /// <summary>Several messages are stacked until their time is up.</summary>
    public void ShowMessage(string text, double seconds = MessageSeconds)
    {
        _messages.Add((text, seconds));
        UpdateMessages();
    }

    /// <summary>Stays until another or an empty hint comes.</summary>
    public void ShowHint(string text)
    {
        _hint.Text = text;
        _hint.Visible = text.Length > 0;
    }

    public void ShowState(GameState game, GameSpeed speed, StructureKind? placing, int? personId, int? structureId, int? enemyId, int? squadId, bool isCampSelected, int? neighborId, int? caravanPostId, int? campaignTargetId, int? settledCampaignId, int? vassalId, bool isLordSelected, Column? column, SettlementPlan? settlement)
    {
        GameDate date = game.Date;
        _date.Text = L.F($"Year {date.Year}, {Texts.Name(date.Season)}, day {date.DayOfSeason} of {GameDate.DaysPerSeason}   (world {game.Map.Seed})");
        _season.Value = date.SeasonProgress;
        _supplies.Text = L.F($"Residents: {game.Villagers}   Housing: {game.Housing}   Reputation: {game.Reputation:F0} of 100\n")
            + string.Join("\n", SupplyLines.Select(line => string.Join("   ", line.Select(r => $"{Texts.Name(r)} {game.Stock[r]}"))))
            + L.F($"\nLasts for: food {Texts.Days((int)Provisions.DaysOfFood(game))}")
            + (Climate.NeedsWinterFire(game.Climate) ? L.F($", winter fire {Texts.Days((int)Provisions.DaysOfCoal(game))}") : L.T(", no winter fire needed"));
        _warning.Text = GetWarning(game);
        _warning.Visible = _warning.Text.Length > 0;
        foreach ((GameSpeed key, Button button) in _speedButtons) button.SetPressedNoSignal(key == speed);

        _storm.IsActive = game.IsStorm;
        _storm.IsMoving = speed != GameSpeed.Paused;
        BuildPanel.ShowState(game, placing);
        NoticePanel.ShowState(game);
        TalkPanel.ShowTalk(game);
        EndPanel.ShowState(game);
        GoalsPanel.ShowState(game);
        ResidentPanel.ShowResident(game, game.Residents.FirstOrDefault(r => r.Id == personId));
        StrangerPanel.ShowStranger(game, game.Strangers.FirstOrDefault(s => s.Id == personId));
        TradePanel.ShowTrade(game, game.Merchant is { } merchant && merchant.Id == personId ? merchant : null);
        StructurePanel.ShowStructure(game, structureId is { } id ? game.Map.FindStructure(id) : null);
        EnemyPanel.ShowEnemy(game, game.Enemies.FirstOrDefault(e => e.Id == enemyId));
        CampPanel.ShowCamp(game, isCampSelected ? game.Camp : null);
        NeighborPanel.ShowNeighbor(game, game.Neighbors.FirstOrDefault(n => n.Id == neighborId));
        SquadPanel.ShowSquad(game, game.Squads.FirstOrDefault(s => s.Id == squadId));
        CaravanPanel.ShowState(game, caravanPostId is { } postId ? game.Map.FindStructure(postId) : null);
        CampaignPanel.ShowState(game, game.FindNeighbor(campaignTargetId ?? 0));
        BattlePanel.ShowState(game, game.FindCampaign(settledCampaignId ?? 0));
        CaptivePanel.ShowCaptive(game, game.Captives.FirstOrDefault(c => c.Id == personId));
        RealmPanel.ShowState(game, vassalId);
        LordPanel.ShowLord(game, isLordSelected);
        ColumnPanel.ShowColumn(game, column);
        SettlerPanel.ShowPlan(game, settlement);
        EnvoyPanel.ShowEnvoy(game, game.Envoy is { } envoy && envoy.Id == personId ? envoy : null);
        MessengerPanel.ShowMessenger(game, game.Messenger is { } messenger && messenger.Id == personId ? messenger : null);
        // A long list of goods needs the entire right edge.
        bool hasLongPanel = TradePanel.Visible || NeighborPanel.HasPrices || BattlePanel.Visible || RealmPanel.Visible;
        if (hasLongPanel) NoticePanel.Visible = false;
        _messageArea.OffsetRight = MessageCenter + MessageWidth / 2 - (hasLongPanel || NeighborPanel.Visible || EnvoyPanel.Visible || MessengerPanel.Visible || LordPanel.Visible || SettlerPanel.Visible ? TradePanelSpace : 0);
        _alarm.Text = game.Squads.Any(s => s is { IsStanding: false, IsAway: false }) ? L.T("All-clear") : L.T("Alarm");
    }

    private void UpdateMessages() => _message.Text = string.Join("\n", _messages.TakeLast(MaxMessages).Select(m => m.Text));

    private static string GetWarning(GameState game)
    {
        var warnings = new List<string>();
        if (!game.FireBurns) warnings.Add(L.T("The fire is out, there is no coal!"));
        else if (Provisions.DaysOfCoal(game) < DaysOfWinterLeft(game.Date)) warnings.Add(L.T("There is not enough coal for the winter."));
        if (game.Stock.Food == 0) warnings.Add(L.T("There is nothing left to eat!"));
        else if (Provisions.DaysOfFood(game) < DaysOfWinterLeft(game.Date)) warnings.Add(L.T("Without more supplies the food will not last the winter."));
        if (game.Villagers > game.Housing) warnings.Add(L.T("Not everyone has a roof over their head."));
        return string.Join("\n", warnings);
    }

    /// <summary>0 in spring and summer, because it is too early for a warning then.</summary>
    private static int DaysOfWinterLeft(GameDate date) => date.Season switch
    {
        Season.Autumn => GameDate.DaysPerSeason,
        Season.Winter => GameDate.DaysPerSeason - date.DayOfSeason,
        _ => 0,
    };

    private PanelContainer CreateStatusPanel()
    {
        var panel = new PanelContainer();
        VBoxContainer rows = Ui.AddRows(panel);
        _date = Ui.AddLabel(rows);

        _season.MaxValue = 1;
        _season.Step = 0.001;
        _season.ShowPercentage = false;
        _season.CustomMinimumSize = new Vector2(0, 6);
        rows.AddChild(_season);

        _supplies = Ui.AddLabel(rows);
        _warning = Ui.AddLabel(rows);
        _warning.AddThemeColorOverride("font_color", Ui.DangerColor);

        var buttons = new HBoxContainer();
        var group = new ButtonGroup();
        AddSpeedButton(buttons, group, L.T("Pause"), GameSpeed.Paused);
        AddSpeedButton(buttons, group, "1x", GameSpeed.Normal);
        AddSpeedButton(buttons, group, "2x", GameSpeed.Fast);
        AddSpeedButton(buttons, group, "5x", GameSpeed.VeryFast);
        _alarm = Ui.AddButton(buttons, L.T("Alarm"));
        _alarm.AddThemeColorOverride("font_color", Ui.DangerColor);
        _alarm.TooltipText = L.T("Calls all healthy residents from work and puts them into squads by the fire.");
        _alarm.Pressed += () => AlarmChosen?.Invoke();
        Ui.AddButton(buttons, L.T("Map")).Pressed += () => MapChosen?.Invoke();
        Ui.AddButton(buttons, L.T("Save")).Pressed += () => SaveChosen?.Invoke();
        Ui.AddButton(buttons, L.T("Load")).Pressed += () => LoadChosen?.Invoke();
        Ui.AddButton(buttons, L.T("Menu")).Pressed += () => MenuChosen?.Invoke();
        rows.AddChild(buttons);
        return panel;
    }

    private void AddSpeedButton(Container parent, ButtonGroup group, string text, GameSpeed speed)
    {
        Button button = Ui.AddToggle(parent, text, group);
        button.Pressed += () => SpeedChosen?.Invoke(speed);
        _speedButtons[speed] = button;
    }

    /// <summary>Hint and messages stacked, exactly between the panels on the left and right.</summary>
    private VBoxContainer CreateMessageArea()
    {
        var area = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        foreach (Label label in new[] { _hint, _message })
        {
            label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            area.AddChild(label);
        }
        area.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterTop);
        area.OffsetLeft = MessageCenter - MessageWidth / 2;
        area.OffsetRight = MessageCenter + MessageWidth / 2;
        area.OffsetTop = 24;
        return area;
    }
}
