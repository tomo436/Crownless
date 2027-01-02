using System;
using System.Collections.Generic;
using System.Linq;
using Crownless.Simulation;
using Crownless.Simulation.Economy;
using Crownless.Simulation.Time;
using Crownless.Simulation.World;
using Godot;
using Resource = Crownless.Simulation.Economy.Resource;

namespace Crownless;

/// <summary>All displays: the bar at the top, the tabs with their windows, details of what is selected, and messages.</summary>
public partial class Hud : CanvasLayer
{
    private const double MessageSeconds = 3;
    private const double NewsSeconds = 8;
    private const int MaxMessages = 4;
    private const float MessageWidth = 480;
    private const int GoalResidents = 10;

    private readonly Label _message = Ui.CreateShadowLabel();
    private readonly Label _hint = Ui.CreateShadowLabel();
    private readonly TopBar _top = new();
    private readonly TabBar _tabs = new();
    private PanelContainer _warningBox = null!, _stepsBox = null!;
    private Label _warning = null!, _steps = null!;
    private Control[] _details = [];
    private bool _isTitle;
    private readonly List<(string Text, double TimeLeft)> _messages = [];
    private VBoxContainer _messageArea = null!;
    private readonly StormOverlay _storm = new();
    private readonly SeasonOverlay _air = new();
    private VBoxContainer _left = null!;

    /// <summary>The window above the tabs.</summary>
    public Tab? OpenTab { get; private set; }

    public BuildPanel BuildPanel { get; } = new();
    public VillageTab VillageTab { get; } = new();
    public TroopsTab TroopsTab { get; } = new();
    public RealmTab RealmTab { get; } = new();
    public ChronicleTab ChronicleTab { get; } = new();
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
    public event Action? GoalsChosen;
    public event Action? MenuChosen;
    public event Action<Tab>? TabChosen;

    public override void _Ready()
    {
        // All texts are translated by L already.
        AutoTranslateMode = AutoTranslateModeEnum.Disabled;
        AddChild(_air);
        AddChild(_storm);
        _left = new VBoxContainer { Position = new Vector2(Ui.Edge, Ui.TopSpace), MouseFilter = Control.MouseFilterEnum.Ignore };
        (_warningBox, _warning) = AddNote(Ui.DangerColor);
        (_stepsBox, _steps) = AddNote(Style.Faint);
        AddChild(_left);
        foreach ((_, Control window) in Windows)
        {
            window.Visible = false;
            AddChild(window);
            window.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomLeft);
            window.GrowVertical = Control.GrowDirection.Begin;
            window.OffsetLeft = Ui.Edge;
            window.OffsetBottom = -Ui.TabSpace;
        }

        _details = [ResidentPanel, StrangerPanel, StructurePanel, EnemyPanel, CampPanel, SquadPanel, TradePanel, NeighborPanel, CampaignPanel, BattlePanel, CaptivePanel, RealmPanel, EnvoyPanel, MessengerPanel, LordPanel, ColumnPanel, SettlerPanel];
        foreach (Control panel in _details)
        {
            AddChild(panel);
            Ui.PlaceTopRight(panel);
        }
        AddChild(NoticePanel);
        Ui.PlaceBottomRight(NoticePanel);
        AddChild(TalkPanel);
        Ui.PlaceBottomCenter(TalkPanel);

        AddChild(_messageArea = CreateMessageArea());

        AddChild(_top);
        _top.SpeedChosen += speed => SpeedChosen?.Invoke(speed);
        _top.AlarmChosen += () => AlarmChosen?.Invoke();
        _top.MenuChosen += () => MenuChosen?.Invoke();
        AddChild(_tabs);
        _tabs.TabChosen += tab => TabChosen?.Invoke(tab);
        _tabs.GoalsChosen += () => GoalsChosen?.Invoke();
        _tabs.MapChosen += () => MapChosen?.Invoke();
        AddChild(CaravanPanel);
        AddChild(MapPanel);
        AddChild(GoalsPanel);
        AddChild(EndPanel);
        AddChild(MenuPanel);
        AddChild(NewGamePanel);
    }

    public override void _Process(double delta)
    {
        // Sizes are only known once the panels are laid out, so this cannot happen together with their contents.
        Vector2 screen = _top.GetViewportRect().Size;
        Control? detail = _details.FirstOrDefault(d => d.Visible);
        float top = detail?.GetRect().End.Y + Ui.Edge ?? Ui.TopSpace;
        NoticePanel.FitHeight(_isTitle ? 0 : screen.Y - Ui.Edge - top);
        _messageArea.OffsetRight = detail is null ? MessageWidth / 2 : Math.Min(MessageWidth / 2, detail.GetRect().Position.X - Ui.Edge - screen.X / 2);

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
            _isTitle = value;
            _top.Visible = _tabs.Visible = _left.Visible = _messageArea.Visible = !value;
            if (!value) return;
            OpenTab = null;
            ShowTab();
            EndPanel.Visible = false;
        }
    }

    /// <summary>Weather in front of the land.</summary>
    public void ShowAir(GameState game, Biome biome, bool isMoving)
    {
        _air.IsMoving = isMoving;
        _air.ShowState(game, biome);
    }

    /// <summary>Several messages are stacked until their time is up.</summary>
    public void ShowMessage(string text, double seconds = MessageSeconds)
    {
        _messages.Add((text, seconds));
        UpdateMessages();
    }

    /// <summary>Like a message, but there is more time to read it.</summary>
    public void ShowNews(string text) => ShowMessage(text, NewsSeconds);

    /// <summary>Opens a window or closes it if it is open already.</summary>
    public void ToggleTab(Tab? tab)
    {
        OpenTab = tab == OpenTab ? null : tab;
        ShowTab();
    }

    private void ShowTab()
    {
        foreach ((Tab tab, Control window) in Windows) window.Visible = tab == OpenTab;
        _stepsBox.Visible = OpenTab is null && _steps.Text.Length > 0;
    }

    private (Tab, Control)[] Windows => [(Tab.Build, BuildPanel), (Tab.Village, VillageTab), (Tab.Troops, TroopsTab), (Tab.Realm, RealmTab), (Tab.Chronicle, ChronicleTab)];

    /// <summary>Stays until another or an empty hint comes.</summary>
    public void ShowHint(string text)
    {
        _hint.Text = text;
        _hint.Visible = text.Length > 0;
    }

    public void ShowState(GameState game, GameSpeed speed, StructureKind? placing, Selection selection)
    {
        _warning.Text = GetWarning(game);
        _warningBox.Visible = _warning.Text.Length > 0;
        List<string> steps = GetNextSteps(game);
        _steps.Text = steps.Count == 0 ? "" : L.T("Next steps\n") + string.Join("\n", steps);
        _stepsBox.Visible = OpenTab is null && steps.Count > 0;
        _top.ShowState(game, speed, isAlarmed: game.Squads.Any(s => s is { IsStanding: false, IsAway: false }));
        _tabs.ShowState(game, OpenTab, MapPanel.Visible);
        VillageTab.ShowState(game);
        TroopsTab.ShowState(game);
        RealmTab.ShowState(game);

        _storm.IsActive = game.IsStorm;
        _storm.IsMoving = speed != GameSpeed.Paused;
        BuildPanel.ShowState(game, placing);
        NoticePanel.ShowState(game);
        TalkPanel.ShowTalk(game);
        EndPanel.ShowState(game);
        GoalsPanel.ShowState(game);
        ResidentPanel.ShowResident(game, game.Residents.FirstOrDefault(r => r.Id == selection.PersonId));
        StrangerPanel.ShowStranger(game, game.Strangers.FirstOrDefault(s => s.Id == selection.PersonId));
        TradePanel.ShowTrade(game, game.Merchant is { } merchant && merchant.Id == selection.PersonId ? merchant : null);
        StructurePanel.ShowStructure(game, selection.StructureId is { } id ? game.Map.FindStructure(id) : null);
        EnemyPanel.ShowEnemy(game, game.Enemies.FirstOrDefault(e => e.Id == selection.EnemyId));
        CampPanel.ShowCamp(game, selection.IsCamp ? game.Camp : null);
        NeighborPanel.ShowNeighbor(game, game.Neighbors.FirstOrDefault(n => n.Id == selection.NeighborId));
        SquadPanel.ShowSquad(game, game.Squads.FirstOrDefault(s => s.Id == selection.SquadId));
        CaravanPanel.ShowState(game, selection.CaravanPostId is { } postId ? game.Map.FindStructure(postId) : null);
        CampaignPanel.ShowState(game, game.FindNeighbor(selection.CampaignTargetId ?? 0));
        BattlePanel.ShowState(game, game.FindCampaign(selection.SettledCampaignId ?? 0));
        CaptivePanel.ShowCaptive(game, game.Captives.FirstOrDefault(c => c.Id == selection.PersonId));
        RealmPanel.ShowState(game, selection.VassalId);
        LordPanel.ShowLord(game, selection.IsLord);
        ColumnPanel.ShowColumn(game, selection.Column);
        SettlerPanel.ShowPlan(game, selection.Settlement);
        EnvoyPanel.ShowEnvoy(game, game.Envoy is { } envoy && envoy.Id == selection.PersonId ? envoy : null);
        MessengerPanel.ShowMessenger(game, game.Messenger is { } messenger && messenger.Id == selection.PersonId ? messenger : null);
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

    /// <summary>A small box at the top left.</summary>
    private (PanelContainer Box, Label Text) AddNote(Color color)
    {
        var box = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin };
        Label text = Ui.AddLabel(Ui.AddRows(box));
        text.AddThemeColorOverride("font_color", color);
        _left.AddChild(box);
        return (box, text);
    }

    /// <summary>Only what is still open. A successor is missing again as soon as they take over or die.</summary>
    private static List<string> GetNextSteps(GameState game)
    {
        var steps = new List<string>();
        if (game.Successor is null) steps.Add(L.T("Appoint a successor (click a resident)"));
        else if (game is { IsDynastySafe: false, Leader.SpouseId: 0 }) steps.Add(L.T("Let your leader marry (click a resident)"));
        if (game.Chronicle.MostResidents < GoalResidents) steps.Add(L.F($"Grow to {GoalResidents} residents"));
        if (game.Date.Year == 1) steps.Add(L.T("Survive the first winter"));
        return steps;
    }

    /// <summary>Hint and messages stacked, below the bar in the middle of the screen.</summary>
    private VBoxContainer CreateMessageArea()
    {
        var area = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        foreach (Label label in new[] { _hint, _message })
        {
            label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            area.AddChild(label);
        }
        area.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterTop);
        area.OffsetLeft = -MessageWidth / 2;
        area.OffsetRight = MessageWidth / 2;
        area.OffsetTop = Ui.TopSpace + 6;
        return area;
    }
}
