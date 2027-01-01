using System;
using System.Collections.Generic;
using System.Linq;
using Crownless.Simulation;
using Crownless.Simulation.Combat;
using Crownless.Simulation.Neighbors;
using Crownless.Simulation.People;
using Crownless.Simulation.Realms;
using Crownless.Simulation.Recruiting;
using Crownless.Simulation.Time;
using Crownless.Simulation.Trade;
using Crownless.Simulation.Victory;
using Crownless.Simulation.World;
using Crownless.Sound;
using Godot;

namespace Crownless;

/// <summary>
/// Entry point of the game: connects game state, time, map, camera and display.
/// Options after "--" for testing: --seed=123, --home=snow or desert, --tick=9000 to simulate ahead, --zoom=0 to 7, --map=1 for the overview map,
/// --save=path.json for another save game, --screenshot=path.png to take a picture and quit, --language=de for another language.
/// </summary>
public partial class Main : Node2D
{
    private const int MaxRandomSeed = 1_000_000;
    private const double NewsSeconds = 8;

    /// <summary>How much the chronicle remembers.</summary>
    private const int MaxLog = 60;

    /// <summary>The main menu shows more of the surroundings.</summary>
    private const int TitleZoom = 3;

    /// <summary>Options that skip the main menu.</summary>
    private static readonly string[] DirectStart = ["seed", "home", "tick", "map", "screenshot"];

    /// <summary>If the mouse moves fewer pixels than this, it was a click and not a drag.</summary>
    private const float ClickTolerance = 6;

    /// <summary>Forces a language for tests. Otherwise the game uses the one the player chose.</summary>
    [Export]
    public string Language { get; set; } = "";

    private readonly TickClock _clock = new();
    private readonly GameCamera _camera = new();
    private readonly Audio _audio = new();
    private Hud _hud = null!;
    private SaveStore _saves = null!;
    private GameState _game = null!;
    private WorldView? _world;
    private GameSpeed _speedBeforePause = GameSpeed.Normal;
    private readonly BuildPreview _preview = new();
    private readonly SettlementPreview _sitePreview = new();
    private Vector2 _mousePosition;
    private Vector2 _rightPressPosition;

    /// <summary>What was reported in this game so far. Kept as news, so that it can be shown in another language.</summary>
    private readonly List<(GameDate Date, News News)> _log = [];
    private bool _isTalkOpen;
    private bool _isPausedForTalk;
    private bool _isPausedForChoice;

    /// <summary>The main menu is open, the village behind it is only for show.</summary>
    private bool _isTitle;

    /// <summary>Seasons since the start of the game when it was last saved automatically.</summary>
    private long _savedSeason;
    private int? _personId;
    private int? _structureId;
    private int? _enemyId;
    private int? _squadId;
    private bool _isCampSelected;
    private int? _neighborId;

    /// <summary>Trading post the caravan panel is open for.</summary>
    private int? _caravanPostId;

    /// <summary>Village the campaign panel is open for.</summary>
    private int? _campaignTargetId;

    /// <summary>Victorious campaign that may decide the fate of a village.</summary>
    private int? _settledCampaignId;

    /// <summary>Vassal selected in the realm panel, 0 for the first one, or null if it is closed.</summary>
    private int? _vassalId;
    private bool _isLordSelected;

    /// <summary>The selected army or group of settlers on the road.</summary>
    private Column? _column;

    /// <summary>Where a daughter village is about to be founded.</summary>
    private SettlementPlan? _settlement;

    public override void _Ready()
    {
        _saves = new SaveStore(GetOption("save") ?? SaveStore.DefaultPath);
        if (GetOption("language") is { } language) Language = language;
        Settings.IsTemporary = Language.Length > 0;
        Settings.Load();
        L.Use(Language.Length > 0 ? Language : Settings.Language);
        ApplyFullscreen();
        Style.Apply();
        AddChild(_audio);
        AddChild(_camera);
        AddChild(_preview);
        AddChild(_sitePreview);
        _hud = CreateHud();
        Ui.ButtonPressed += PlayClick;

        // Whoever asks for a certain world wants to play it at once.
        if (DirectStart.Any(o => GetOption(o) is not null)) StartGame(CreateRequestedGame());
        else OpenTitle();

        if (int.TryParse(GetOption("zoom"), out int zoom)) _camera.SetZoomLevel(zoom);
        if (GetOption("map") is not null) ToggleMap();
        if (GetOption("screenshot") is { } path) SaveScreenshotAndQuit(path);
    }

    /// <summary>The world described by the options.</summary>
    private static GameState CreateRequestedGame()
    {
        Biome home = Enum.TryParse(GetOption("home"), ignoreCase: true, out Biome chosen) ? chosen : Biome.Grassland;
        GameState game = GameState.NewGame(int.TryParse(GetOption("seed"), out int seed) ? seed : RandomSeed(), home);
        if (int.TryParse(GetOption("tick"), out int ticks))
        {
            for (int i = 0; i < ticks; i++) game.Advance();
        }
        return game;
    }

    private Hud CreateHud()
    {
        var hud = new Hud();
        hud.SpeedChosen += SetSpeed;
        hud.TabChosen += ToggleTab;
        hud.GoalsChosen += ToggleGoals;
        hud.VillageTab.ResidentChosen += ShowPerson;
        hud.VillageTab.WorkplaceChosen += ShowWorkplace;
        hud.MenuChosen += ToggleMenu;
        hud.MenuPanel.CloseChosen += ToggleMenu;
        hud.MenuPanel.NewGameChosen += ChooseNewWorld;
        hud.MenuPanel.TitleChosen += OpenTitle;
        hud.MenuPanel.QuitChosen += Quit;
        hud.MenuPanel.LanguageChosen += SwitchLanguage;
        hud.MenuPanel.FullscreenToggled += () =>
        {
            Settings.SetFullscreen(!Settings.IsFullscreen);
            ApplyFullscreen();
        };
        hud.MenuPanel.VolumeChanged += Audio.ApplyVolumes;
        hud.MenuPanel.SaveChosen += SaveInSlot;
        hud.MenuPanel.LoadChosen += Load;
        hud.BuildPanel.KindChosen += ToggleBuilding;
        hud.StructurePanel.PriorityChosen += SetPriority;
        hud.StructurePanel.DemolishChosen += Demolish;
        hud.StructurePanel.ProductChosen += SetProduct;
        hud.StructurePanel.RecruitChosen += Recruit;
        hud.StructurePanel.DischargeChosen += Discharge;
        hud.StructurePanel.PayToggled += TogglePay;
        hud.ResidentPanel.SuccessorChosen += NameSuccessor;
        hud.EndPanel.LoadChosen += () => Load(_saves.Quick);
        hud.ResidentPanel.MarriageChosen += Marry;
        hud.EndPanel.NewGameChosen += ChooseNewWorld;
        hud.NewGamePanel.CloseChosen += ChooseNewWorld;
        hud.NewGamePanel.StartChosen += StartNewWorld;
        hud.GoalsPanel.CloseChosen += ToggleGoals;
        hud.NoticePanel.FireChosen += ShowStructure;
        hud.NoticePanel.SickChosen += () =>
        {
            // Every click shows the next patient.
            List<Resident> sick = _game.Residents.Where(r => r.IsSick).ToList();
            if (sick.Count > 0) ShowPerson(sick[(sick.FindIndex(r => r.Id == _personId) + 1) % sick.Count].Id);
        };
        hud.StrangerPanel.TalkChosen += () => TalkTo(_personId);
        hud.NoticePanel.StrangerChosen += ShowPerson;
        hud.NoticePanel.AnimalChosen += kind => ShowEnemy(_game.Animals.FirstOrDefault(a => a.Kind == kind));
        hud.NoticePanel.RaiderChosen += () => ShowEnemy(_game.Bandits.FirstOrDefault(b => b.CaravanId == 0 && (b.State == BanditState.Raiding || b.Carrying is not null)));
        hud.NoticePanel.MerchantChosen += ShowPerson;
        hud.TradePanel.BuyChosen += resource => Trade(_game.TryBuy(resource));
        hud.TradePanel.SellChosen += resource => Trade(_game.TrySell(resource));
        hud.NoticePanel.EnvoyChosen += ShowEnvoy;
        hud.NoticePanel.ArmyChosen += ShowArmy;
        hud.NoticePanel.MarchChosen += () =>
        {
            if (_game.Kingdoms.FirstOrDefault(k => k.March is { IsWar: false }) is { } kingdom) ShowMarch(kingdom);
        };
        hud.RealmTab.WarChosen += ShowWar;
        hud.ColumnPanel.TargetChosen += tile => ShowPlace(WorldView.ToPixel(tile));
        hud.EnvoyPanel.AnswerChosen += AnswerEnvoy;
        hud.NoticePanel.MessengerChosen += ShowMessenger;
        hud.NoticePanel.PleaChosen += ShowVillage;
        hud.MessengerPanel.VillageChosen += ShowVillage;
        hud.MessengerPanel.AnswerChosen += AnswerMessenger;
        hud.NeighborPanel.QuestionAsked += ShowState;
        hud.NeighborPanel.BreakChosen += BreakAlliance;
        hud.NeighborPanel.AllianceChosen += OfferAlliance;
        hud.NoticePanel.CampChosen += ShowCamp;
        hud.CampPanel.PayChosen += PayBandits;
        hud.CampPanel.RecruitChosen += RecruitBandits;
        hud.CampPanel.AttackChosen += () => ShowOrder(_game.AttackCamp());
        hud.NeighborPanel.VisitChosen += VisitNeighbor;
        hud.NeighborPanel.CaravanChosen += () => EquipCaravan(NeighborPanel.FindFreePost(_game)?.Id, _neighborId);
        hud.NeighborPanel.CampaignChosen += () => PlanCampaign(_neighborId);
        hud.CampaignPanel.SendChosen += SendCampaign;
        hud.CampaignPanel.CloseChosen += Cancel;
        hud.StructurePanel.EquipChosen += () => EquipCaravan(_structureId, null);
        hud.StructurePanel.CancelCaravanChosen += CancelCaravan;
        hud.NoticePanel.CaravanChosen += ShowCaravan;
        hud.RealmTab.CaravanChosen += ShowCaravan;
        hud.RealmTab.VillageChosen += ShowVillage;
        hud.CaravanPanel.SendChosen += SendCaravan;
        hud.CaravanPanel.CloseChosen += Cancel;
        hud.EnemyPanel.AttackChosen += () => Attack(_enemyId);
        hud.AlarmChosen += ToggleAlarm;
        hud.MapChosen += ToggleMap;
        hud.MapPanel.CloseChosen += ToggleMap;
        hud.MapPanel.PlaceChosen += place =>
        {
            ToggleMap();
            ShowPlace(place);
        };
        hud.MapPanel.SettlingChosen += ChooseSite;
        hud.NeighborPanel.ResettlingChosen += () =>
        {
            if (_game.FindNeighbor(_neighborId ?? 0) is { } ruin) PlanSettlement(_game.PlanSettlement(ruin));
        };
        hud.SettlerPanel.SendChosen += SendSettlers;
        hud.SettlerPanel.CloseChosen += Cancel;
        hud.SettlerPanel.Changed += ShowState;
        hud.RealmTab.SettlersChosen += () =>
        {
            if (_game.Settlers.FirstOrDefault(s => s.AreYours) is { } settlers) ShowColumn(settlers);
        };
        hud.TroopsTab.SquadChosen += ShowSquad;
        hud.SquadPanel.HoldChosen += () => OrderSquad(squad => _game.Hold(squad));
        hud.SquadPanel.RetreatChosen += () => OrderSquad(squad =>
        {
            _game.Retreat(squad);
            return OrderResult.Ok;
        });
        hud.SquadPanel.DismissChosen += DismissSquad;
        hud.SquadPanel.EndCampaignChosen += EndCampaign;
        hud.SquadPanel.QuestionAsked += ShowState;
        hud.SquadPanel.AttackChosen += AttackVillage;
        hud.SquadPanel.SettleChosen += () => ShowVictory(SelectedCampaign);
        hud.BattlePanel.DecisionMade += SettleBattle;
        hud.NoticePanel.CaptivesChosen += () => ShowCaptives(areOurs: true);
        hud.TroopsTab.CaptivesChosen += () => ShowCaptives(areOurs: false);
        hud.RealmTab.RealmChosen += () => ShowRealm(0);
        hud.RealmTab.LordChosen += ShowLord;
        hud.LordPanel.QuestionAsked += ShowState;
        hud.LordPanel.JumpChosen += () =>
        {
            if (_game.Lord is { } lord) ShowNeighbor(_game.FindNeighbor(lord.KingdomId)!);
        };
        hud.LordPanel.RansomChosen += () =>
        {
            _game.TryBuyFreedom();
            ShowState();
        };
        hud.LordPanel.RevoltChosen += () =>
        {
            _game.TryRevolt();
            ShowState();
        };
        hud.EnvoyPanel.QuestionAsked += ShowState;
        hud.NeighborPanel.TributeChosen += () => ShowRealm(_neighborId ?? 0);
        hud.NeighborPanel.NegotiationChosen += Negotiate;
        hud.RealmPanel.VassalChosen += ShowRealm;
        hud.RealmPanel.TributeChosen += SetTribute;
        hud.RealmPanel.RenameChosen += RenameRealm;
        hud.RealmPanel.QuestionAsked += ShowState;
        hud.RealmPanel.JumpChosen += () =>
        {
            if (SelectedVassal is { } vassal) ShowNeighbor(vassal);
        };
        hud.RealmPanel.ReleaseChosen += ReleaseVassal;
        hud.RealmPanel.StationChosen += () => PlanCampaign(SelectedVassal?.Id);
        hud.CaptivePanel.NextChosen += ShowPerson;
        hud.CaptivePanel.ReleaseChosen += ReleaseCaptive;
        hud.CaptivePanel.RansomChosen += RansomCaptive;
        hud.CaptivePanel.PersuadeChosen += PersuadeCaptive;
        hud.TalkPanel.AskChosen += AskForWish;
        hud.TalkPanel.MealChosen += ShareMeal;
        hud.TalkPanel.OfferChosen += MakeOffer;
        hud.TalkPanel.EndChosen += EndTalk;
        AddChild(hud);
        return hud;
    }

    /// <summary>Texts are set when a panel is created, so all of them are created anew.</summary>
    private void SwitchLanguage()
    {
        L.Use(L.Language == L.German ? L.English : L.German);
        Settings.SetLanguage(L.Language);
        bool isMenuOpen = _hud.MenuPanel.Visible;
        MenuPage page = _hud.MenuPanel.Page;
        Hud old = _hud;
        _hud = CreateHud();
        _hud.ToggleTab(old.OpenTab);
        ShowLog();
        old.QueueFree();
        if (_game.IsTalking) _hud.TalkPanel.Say(Texts.Greeting(_game.TalkPartner!.Kind));
        if (isMenuOpen) _hud.MenuPanel.Open(_saves, _isTitle, page);
        ShowState();
    }

    public override void _Process(double delta)
    {
        WorldTime.Advance(delta, _clock.Speed == GameSpeed.Paused);
        int ticks = _clock.Advance(delta);
        for (int i = 0; i < ticks && !_game.IsLost; i++) _game.Advance();
        if (ticks > 0) ShowState();
        IReadOnlyList<Blow> blows = _game.TakeBlows();
        _world?.ShowBlows(_game, blows);
        PlaySounds(blows, delta);
        if (_game.IsLost && _clock.Speed != GameSpeed.Paused) SetSpeed(GameSpeed.Paused);
        if (!_isTitle && Season(_game) != _savedSeason) SaveAutomatically();
        if (_game.IsTalking != _isTalkOpen && !_isTitle) ToggleTalk();
        // In every frame, so that the figures also move smoothly between ticks.
        _world?.ShowCreatures(_game, _clock.TickFraction, _personId, _enemyId, _squadId, _column);
        _world?.ShowLife(_game, _clock.TickFraction, _clock.Speed, delta);
        _hud.ShowAir(_game, _game.Map.GetBiome(CenterTile), _clock.Speed != GameSpeed.Paused);
        _hud.MapPanel.ShowState(_game, VisibleWorld);
        ShowPreview(delta);
    }

    private void PlayClick() => _audio.Play(Effect.Click);

    public override void _ExitTree() => Ui.ButtonPressed -= PlayClick;

    private void PlaySounds(IReadOnlyList<Blow> blows, double delta)
    {
        Rect2 visible = VisibleWorld;
        _audio.Update(_game, visible, _clock.Speed != GameSpeed.Paused, delta);
        List<Blow> seen = blows.Where(b => visible.HasPoint(WorldView.ToPixel(b.To))).ToList();
        if (seen.Any(b => b.IsArrow)) _audio.Play(Effect.Arrow);
        if (seen.Any(b => !b.IsArrow)) _audio.Play(Effect.Blades);
    }

    public override void _Input(InputEvent @event)
    {
        if (@event is InputEventMouse mouse) _mousePosition = mouse.Position;
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is not InputEventMouseButton click) return;

        switch (click)
        {
            case { ButtonIndex: MouseButton.Left, Pressed: true }:
                if (_preview.Kind is { } kind) Build(kind);
                else if (_sitePreview.IsChoosing) ChoosePlace(ToWorld(click.Position));
                else Select(ToWorld(click.Position));
                break;
            case { ButtonIndex: MouseButton.Right, Pressed: true }:
                _rightPressPosition = click.Position;
                break;
            case { ButtonIndex: MouseButton.Right } when click.Position.DistanceTo(_rightPressPosition) < ClickTolerance:
                if (_preview.Kind is null && !_sitePreview.IsChoosing) SendLeader(ToWorld(click.Position));
                else Cancel();
                break;
        }
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Echo: false } key) return;

        if (_hud.MenuPanel.Visible && !_hud.NewGamePanel.Visible)
        {
            if (key.Keycode == Key.Escape && !_hud.MenuPanel.GoBack() && !_isTitle) ToggleMenu();
            return;
        }
        switch (key.Keycode)
        {
            case Key.Space: TogglePause(); break;
            case Key.Key1: SetSpeed(GameSpeed.Normal); break;
            case Key.Key2: SetSpeed(GameSpeed.Fast); break;
            case Key.Key3: SetSpeed(GameSpeed.VeryFast); break;
            case Key.M: ToggleAlarm(); break;
            case Key.K: ToggleMap(); break;
            case Key.B: ToggleTab(Tab.Build); break;
            case Key.V: ToggleTab(Tab.Village); break;
            case Key.T: ToggleTab(Tab.Troops); break;
            case Key.R: ToggleTab(Tab.Realm); break;
            case Key.C: ToggleTab(Tab.Chronicle); break;
            case Key.G: ToggleGoals(); break;
            case Key.H: CenterOnVillage(); break;
            case Key.Escape when _hud.NewGamePanel.Visible: ChooseNewWorld(); break;
            case Key.Escape when _hud.GoalsPanel.Visible: ToggleGoals(); break;
            case Key.Escape when _hud.MapPanel.Visible: ToggleMap(); break;
            case Key.Escape when HasSelection: Cancel(); break;
            case Key.Escape when _hud.OpenTab is { } tab: ToggleTab(tab); break;
            case Key.Escape: ToggleMenu(); break;
            case Key.F5: Save(); break;
            case Key.F9: Load(_saves.Quick); break;
            case Key.N: ChooseNewWorld(); break;
        }
    }

    private static int RandomSeed() => Random.Shared.Next(MaxRandomSeed);

    /// <summary>Something is selected or about to be placed, which Esc cancels first.</summary>
    private bool HasSelection => _preview.Kind is not null || _sitePreview.IsChoosing || _isCampSelected || _isLordSelected || _column is not null || _settlement is not null
        || new[] { _personId, _structureId, _enemyId, _squadId, _neighborId, _caravanPostId, _campaignTargetId, _settledCampaignId, _vassalId }.Any(id => id is not null);

    private void ToggleTab(Tab tab)
    {
        if (_isTitle) return;
        _hud.ToggleTab(tab);
        ShowState();
    }

    private void ShowLog() => _hud.ChronicleTab.ShowEntries(_log.Select(e => (L.F($"Year {e.Date.Year}, {Texts.Name(e.Date.Season)}, day {e.Date.DayOfSeason} of {GameDate.DaysPerSeason}"), Texts.Describe(e.News))).ToList());

    private void ToggleMenu()
    {
        if (Close(_hud.MenuPanel)) return;
        PauseForChoice();
        _hud.MenuPanel.Open(_saves, isTitle: false);
    }

    /// <summary>Leaves the game and shows the main menu in front of a small village.</summary>
    private void OpenTitle()
    {
        SaveAutomatically();
        StartGame(GameState.NewGame(RandomSeed()));
        _isTitle = true;
        SetSpeed(GameSpeed.Normal);
        _camera.SetZoomLevel(TitleZoom);
        _hud.MenuPanel.Open(_saves, isTitle: true);
    }

    private void Quit()
    {
        SaveAutomatically();
        GetTree().Quit();
    }

    public override void _Notification(int what)
    {
        // The window is about to close.
        if (what == NotificationWMCloseRequest) SaveAutomatically();
    }

    private static void ApplyFullscreen()
    {
        if (Settings.IsTemporary) return;
        DisplayServer.WindowSetMode(Settings.IsFullscreen ? DisplayServer.WindowMode.Fullscreen : DisplayServer.WindowMode.Windowed);
    }

    /// <summary>Opens or closes the choice of a homeland. Time stands still meanwhile.</summary>
    private void ChooseNewWorld()
    {
        // The menu below it stays open.
        if (_hud.MenuPanel.Visible)
        {
            if (_hud.NewGamePanel.Visible) _hud.NewGamePanel.Visible = false;
            else _hud.NewGamePanel.Open();
            return;
        }
        if (Close(_hud.NewGamePanel)) return;
        PauseForChoice();
        _hud.NewGamePanel.Open();
    }

    private void ToggleGoals()
    {
        if (!Close(_hud.GoalsPanel)) ShowGoals(null);
    }

    /// <param name="reached">The goal to celebrate, or null.</param>
    private void ShowGoals(VictoryGoal? reached)
    {
        PauseForChoice();
        _hud.GoalsPanel.Open(_game, reached);
    }

    private void PauseForChoice()
    {
        if (_clock.Speed == GameSpeed.Paused) return;
        _isPausedForChoice = true;
        SetSpeed(GameSpeed.Paused);
    }

    /// <summary>Hides a panel that covers the game, and lets time go on if it stopped for it.</summary>
    /// <returns>False if it was not open.</returns>
    private bool Close(Control panel)
    {
        if (!panel.Visible) return false;
        panel.Visible = false;
        if (_isPausedForChoice && _clock.Speed == GameSpeed.Paused) SetSpeed(_speedBeforePause);
        _isPausedForChoice = false;
        return true;
    }

    private void StartNewWorld(Biome home, bool hasDisasters, int? seed)
    {
        SaveAutomatically();
        _hud.NewGamePanel.Visible = false;
        _isPausedForChoice = false;
        StartGame(GameState.NewGame(seed ?? RandomSeed(), home, hasDisasters));
        SetSpeed(GameSpeed.Normal);
    }

    private void StartGame(GameState game)
    {
        _hud.EndPanel.Cause = "";
        _game = game;
        _log.Clear();
        ShowLog();
        if (_isTitle) _camera.SetZoomLevel(GameCamera.DefaultZoomLevel);
        _isTitle = false;
        _savedSeason = Season(game);
        _hud.MenuPanel.Visible = false;
        _isTalkOpen = false;
        _isPausedForTalk = false;
        _isPausedForChoice = false;
        _hud.GoalsPanel.Visible = false;
        Deselect();
        _preview.Stop();
        _world?.QueueFree();
        _world = new WorldView(game.Map);
        AddChild(_world);
        _camera.SetBounds(_world.PixelSize);
        CenterOnVillage();
        ShowState();
    }

    private void ShowState()
    {
        _world?.ShowState(_game, _structureId, _isCampSelected, _neighborId);
        IReadOnlyList<News> news = _game.TakeNews();
        if (!_isTitle)
        {
            _audio.Play(news);
            ShowNews(news);
        }
        _hud.ShowState(_game, _clock.Speed, _preview.Kind, _personId, _structureId, _enemyId, _squadId, _isCampSelected, _neighborId, _caravanPostId, _campaignTargetId, _settledCampaignId, _vassalId, _isLordSelected, _column, _settlement);
        _hud.IsTitle = _isTitle;
    }

    /// <summary>The part of the world the screen currently shows.</summary>
    private Rect2 VisibleWorld => GetCanvasTransform().AffineInverse() * GetViewportRect();

    private TilePos CenterTile
    {
        get
        {
            TilePos center = WorldView.ToTile(VisibleWorld.GetCenter());
            return new TilePos(Math.Clamp(center.X, 0, _game.Map.Width - 1), Math.Clamp(center.Y, 0, _game.Map.Height - 1));
        }
    }

    private void ToggleMap()
    {
        _hud.MapPanel.Toggle(_game, VisibleWorld);
        ShowState();
    }

    private Vector2 ToWorld(Vector2 screenPosition) => GetCanvasTransform().AffineInverse() * screenPosition;

    private void Select(Vector2 worldPosition)
    {
        _caravanPostId = null;
        _campaignTargetId = null;
        _vassalId = null;
        _isLordSelected = false;
        _personId = _world?.FindPersonAt(worldPosition);
        _enemyId = _personId is null ? _world?.FindEnemyAt(worldPosition) : null;
        _column = _personId is null && _enemyId is null ? _world?.FindColumnAt(worldPosition) : null;
        bool isPlace = _personId is null && _enemyId is null && _column is null;
        _structureId = isPlace ? _world?.FindStructureAt(worldPosition) : null;
        _isCampSelected = isPlace && IsCampAt(worldPosition);
        _neighborId = isPlace && _structureId is null && !_isCampSelected ? FindNeighborAt(worldPosition)?.Id : null;
        // Anyone who belongs to a squad stands for the whole squad.
        int squadId = _game.Residents.FirstOrDefault(r => r.Id == _personId)?.SquadId ?? 0;
        _squadId = squadId == 0 ? null : squadId;
        if (_squadId is not null) _personId = null;
        ShowState();
    }

    private void Deselect()
    {
        _personId = null;
        _structureId = null;
        _enemyId = null;
        _squadId = null;
        _isCampSelected = false;
        _neighborId = null;
        _caravanPostId = null;
        _campaignTargetId = null;
        _settledCampaignId = null;
        _vassalId = null;
        _isLordSelected = false;
        _column = null;
        _settlement = null;
        _sitePreview.Stop();
    }

    private bool IsCampAt(Vector2 worldPosition) => _game.Camp is { } camp && camp.Contains(WorldView.ToTile(worldPosition));

    private Neighbor? FindNeighborAt(Vector2 worldPosition) => _game.Neighbors.FirstOrDefault(n => n.Contains(WorldView.ToTile(worldPosition)));

    /// <summary>Selects a village if there is one here, but not while a place for a new one is being chosen.</summary>
    private void ShowPlace(Vector2 worldPosition)
    {
        if (!_sitePreview.IsChoosing && FindNeighborAt(worldPosition) is { } neighbor) ShowNeighbor(neighbor);
        else _camera.JumpTo(worldPosition);
    }

    private void ShowNeighbor(Neighbor neighbor)
    {
        Cancel();
        _neighborId = neighbor.Id;
        _camera.JumpTo(WorldView.ToPixel(neighbor.Center));
        ShowState();
    }

    private void VisitNeighbor()
    {
        if (_game.Neighbors.FirstOrDefault(n => n.Id == _neighborId) is { } neighbor) ShowOrder(_game.Visit(neighbor));
    }

    /// <param name="neighborId">Destination that is already certain, otherwise the last one stays.</param>
    private void EquipCaravan(int? postId, int? neighborId)
    {
        if (postId is null) return;
        Cancel();
        if (neighborId is { } id) _hud.CaravanPanel.SetTarget(id);
        _caravanPostId = postId;
        ShowState();
    }

    private void SendCaravan(CaravanPlan plan)
    {
        if (_caravanPostId is not { } id || _game.Map.FindStructure(id) is not { } post) return;
        CaravanProblem problem = _game.SendCaravan(post, plan);
        _hud.ShowMessage(problem == CaravanProblem.None ? L.T("The carriers are gathering at the trading post.") : Texts.Describe(problem));
        if (problem == CaravanProblem.None) Cancel();
        else ShowState();
    }

    private void PlanCampaign(int? target)
    {
        Cancel();
        _campaignTargetId = target;
        ShowState();
    }

    private void SendCampaign(IReadOnlyCollection<int> squadIds)
    {
        if (_campaignTargetId is not { } id || _game.FindNeighbor(id) is not { } target) return;
        CampaignProblem problem = _game.SendCampaign(target, squadIds);
        _hud.ShowMessage(problem == CampaignProblem.None ? L.T("The squads are gathering at the storage and packing provisions.") : Texts.Describe(problem));
        if (problem == CampaignProblem.None) ShowSquad(squadIds.First());
        else ShowState();
    }

    /// <summary>Cancels the campaign of the selected squad or calls it home.</summary>
    private void EndCampaign()
    {
        if (SelectedCampaign is { } campaign) _game.TryEnd(campaign);
        ShowState();
    }

    /// <summary>The campaign of the selected squad.</summary>
    private Campaign? SelectedCampaign => _game.Squads.FirstOrDefault(s => s.Id == _squadId) is { } squad ? _game.FindCampaign(squad.CampaignId) : null;

    private void AttackVillage()
    {
        if (SelectedCampaign is { } campaign) ShowOrder(_game.AttackVillage(campaign));
    }

    /// <summary>Time stops so that the decision can be made calmly.</summary>
    private void ShowVictory(Campaign? campaign)
    {
        if (campaign is null) return;
        _preview.Stop();
        Deselect();
        _settledCampaignId = campaign.Id;
        SetSpeed(GameSpeed.Paused);
    }

    private void SettleBattle(Settlement settlement, bool takesCaptives)
    {
        if (_game.FindCampaign(_settledCampaignId ?? 0) is not { } campaign || !_game.TrySettle(campaign, settlement, takesCaptives)) return;
        if (settlement == Settlement.Subjugate)
        {
            // Time keeps standing still so that the tribute can be set right away.
            ShowRealm(campaign.NeighborId);
            return;
        }
        Cancel();
        if (_clock.Speed == GameSpeed.Paused) SetSpeed(_speedBeforePause);
    }

    private void ShowRealm(int vassalId)
    {
        Cancel();
        _vassalId = vassalId;
        ShowState();
    }

    private void ShowLord()
    {
        Cancel();
        _isLordSelected = true;
        ShowState();
    }

    private Neighbor? SelectedVassal => _vassalId is null ? null : _game.Vassals.FirstOrDefault(v => v.Id == _vassalId) ?? _game.Vassals.FirstOrDefault();

    /// <summary>The leader asks the village they are standing in to submit.</summary>
    private void Negotiate()
    {
        if (_game.FindNeighbor(_neighborId ?? 0) is not { } village) return;
        if (_game.TryNegotiate(village))
        {
            SetSpeed(GameSpeed.Paused);
            ShowRealm(village.Id);
            return;
        }
        _hud.ShowMessage(L.F($"{village.Name} wants to stay free."), NewsSeconds);
        ShowState();
    }

    /// <summary>The leader offers an alliance to the village they are standing in.</summary>
    private void OfferAlliance()
    {
        if (_game.FindNeighbor(_neighborId ?? 0) is not { } village) return;
        if (!_game.TryAlly(village)) _hud.ShowMessage(L.F($"{village.Name} does not want an alliance."), NewsSeconds);
        ShowState();
    }

    private void BreakAlliance()
    {
        if (_game.FindNeighbor(_neighborId ?? 0) is { } village) _game.TryBreakAlliance(village);
        ShowState();
    }

    private void SetTribute(TributeLevel gold, TributeLevel goods, TributeLevel troops)
    {
        if (SelectedVassal is { } vassal) _game.SetTribute(vassal, gold, goods, troops);
        ShowState();
    }

    private void RenameRealm(string name, int color)
    {
        if (!_game.TryRenameRealm(name, color)) _hud.ShowMessage(L.T("Your realm needs a name."));
        ShowState();
    }

    private void ReleaseVassal()
    {
        if (SelectedVassal is { } vassal && _game.TryReleaseVassal(vassal)) _hud.ShowMessage(L.F($"{vassal.Name} is free again and thanks you."), NewsSeconds);
        ShowState();
    }

    private Captive? SelectedCaptive => _game.Captives.FirstOrDefault(c => c.Id == _personId);

    private void ShowCaptives(bool areOurs)
    {
        if (_game.Captives.FirstOrDefault(c => c.IsOurs == areOurs) is { } captive) ShowPerson(captive.Id);
    }

    private void ReleaseCaptive()
    {
        if (SelectedCaptive is { } captive && _game.TryRelease(captive)) _hud.ShowMessage(L.F($"{captive.Person.Name} thanks you and goes home."), NewsSeconds);
        Cancel();
    }

    private void RansomCaptive()
    {
        if (SelectedCaptive is not { } captive) return;
        int price = _game.GetRansom(captive);
        if (!_game.TryRansom(captive)) return;
        _hud.ShowMessage(captive.IsOurs ? L.F($"{captive.Person.Name} is free and heads home.") : L.F($"{captive.Person.Name} returns home. You receive {price} gold."), NewsSeconds);
        ShowState();
    }

    private void PersuadeCaptive()
    {
        if (SelectedCaptive is not { } captive) return;
        _hud.ShowMessage(_game.TryPersuade(captive) ? L.F($"{captive.Person.Name} stays and moves to your village!") : L.F($"{captive.Person.Name} does not want to stay with you."), NewsSeconds);
        ShowState();
    }

    private void CancelCaravan()
    {
        if (_structureId is { } id && _game.FindCaravan(id) is { } caravan) _game.TryCancel(caravan);
        ShowState();
    }

    private void ShowCaravan(int id)
    {
        if (_game.FindCaravan(id) is { } caravan && _game.GetMembers(caravan).FirstOrDefault() is { } first) ShowPerson(first.Id);
    }

    private void ToggleBuilding(StructureKind kind)
    {
        bool isSame = _preview.Kind == kind;
        Cancel();
        if (isSame) return;
        _preview.Start(kind);
        ShowState();
    }

    private void Cancel()
    {
        _preview.Stop();
        Deselect();
        ShowState();
    }

    private void ShowPreview(double delta)
    {
        _preview.Update(_game, ToWorld(_mousePosition), delta);
        _sitePreview.Update(_game, ToWorld(_mousePosition), delta);
        _hud.ShowHint(_preview.Kind is not null ? Texts.Describe(_preview.Result) : !_sitePreview.IsChoosing ? ""
            : _sitePreview.Problem == SettleProblem.None ? L.T("Click to found the village here, Esc to cancel") : Texts.Describe(_sitePreview.Problem));
    }

    private void Build(StructureKind kind)
    {
        // The preview may be one frame old, so the place directly under the mouse counts.
        _preview.Start(kind);
        ShowPreview(0);
        if (_game.TryBuild(kind, _preview.Tile) != PlacementResult.Ok) return;
        _audio.Play(Effect.Place);
        // A wall consists of many pieces, everything else can be repeated with Shift.
        if (kind == StructureKind.Wall || Input.IsKeyPressed(Key.Shift)) ShowState();
        else Cancel();
    }

    private void SetProduct(Simulation.Economy.Resource product)
    {
        if (_structureId is { } id && _game.Map.FindStructure(id) is { Product: not null } structure) _game.SetProduct(structure, product);
        ShowState();
    }

    private void Recruit(SoldierKind kind)
    {
        if (_structureId is { } id && _game.Map.FindStructure(id) is { } barracks && _game.Recruit(barracks, kind) is var problem and not RecruitProblem.None)
        {
            _hud.ShowMessage(Texts.Describe(problem, kind));
        }
        ShowState();
    }

    private void Discharge(int id)
    {
        if (_game.Residents.FirstOrDefault(r => r.Id == id) is { } soldier) _game.Discharge(soldier);
        ShowState();
    }

    private void TogglePay()
    {
        _game.PaysSoldiers = !_game.PaysSoldiers;
        ShowState();
    }

    private void Trade(bool isDone)
    {
        if (!isDone) _hud.ShowMessage(L.T("This exchange is not possible right now."));
        ShowState();
    }

    private void SetPriority(WorkPriority priority)
    {
        if (_structureId is { } id && _game.Map.FindStructure(id) is { } structure) _game.SetPriority(structure, priority);
        ShowState();
    }

    private void Demolish()
    {
        if (_structureId is { } id && _game.Map.FindStructure(id) is { } structure) _game.TryDemolish(structure);
        ShowState();
    }

    private void ShowNews(IReadOnlyList<News> news)
    {
        if (news.Count > 0)
        {
            _log.AddRange(news.Select(n => (_game.Date, n)));
            _log.RemoveRange(0, Math.Max(0, _log.Count - MaxLog));
            ShowLog();
        }
        foreach (News item in news)
        {
            _hud.ShowMessage(Texts.Describe(item), NewsSeconds);
            if (item is TributeDemanded) ShowDemand();
            // They all require a decision, so time stops.
            if (item is EnvoyArrived or InvasionArrived or HelpRequested or AllianceOffered)
            {
                SetSpeed(GameSpeed.Paused);
                if (item is EnvoyArrived) ShowEnvoy();
                else if (item is HelpRequested or AllianceOffered) ShowMessenger();
                else ShowArmy();
            }
            if (item is GoalReached goal) ShowGoals(goal.Goal);
            if (item is BecameVassal)
            {
                SetSpeed(GameSpeed.Paused);
                ShowLord();
            }
            if (item is VillageDefeated defeat && _game.Neighbors.FirstOrDefault(n => n.Name == defeat.Village)?.Battle is { } battle) ShowVictory(_game.FindCampaign(battle.CampaignId));
            if (item is RevoltStarted revolt && _game.Neighbors.FirstOrDefault(n => n.Name == revolt.Village) is { } rebels)
            {
                SetSpeed(GameSpeed.Paused);
                ShowNeighbor(rebels);
            }
            if (item is ResidentDied { WasLeader: true }) _hud.EndPanel.Cause = Texts.Describe(item);
        }
    }

    private void NameSuccessor()
    {
        if (_game.Residents.FirstOrDefault(r => r.Id == _personId) is { IsLeader: false } resident) _game.NameSuccessor(resident);
        ShowState();
    }

    private void Marry()
    {
        if (_game.Residents.FirstOrDefault(r => r.Id == _personId) is { } resident) _game.TryMarry(resident);
        ShowState();
    }

    private void ShowWorkplace(StructureKind kind)
    {
        if (Workplaces.FindBest(_game, kind) is { } structure) ShowStructure(structure.Id);
    }

    private void ShowStructure(int id)
    {
        if (_game.Map.FindStructure(id) is not { } structure) return;
        Cancel();
        _structureId = id;
        _camera.JumpTo(WorldView.ToPixel(structure.Position));
        ShowState();
    }

    private void SendLeader(Vector2 worldPosition)
    {
        if (_game.Squads.Any(s => s.Id == _squadId))
        {
            SendSquad(worldPosition);
            return;
        }
        int? person = _world?.FindPersonAt(worldPosition);
        int? enemy = _world?.FindEnemyAt(worldPosition);
        if (_game.Strangers.Any(s => s.Id == person)) TalkTo(person);
        else if (_game.Merchant is { } merchant && merchant.Id == person) ShowPerson(merchant.Id);
        else if (_game.Envoy is { } envoy && envoy.Id == person) ShowPerson(envoy.Id);
        else if (_game.Messenger is { } messenger && messenger.Id == person) ShowPerson(messenger.Id);
        else if (enemy is not null) Attack(enemy);
        else if (IsCampAt(worldPosition)) ShowOrder(_game.AttackCamp());
        else ShowOrder(_game.SendLeader(WorldView.ToTile(worldPosition)));
    }

    private void TalkTo(int? strangerId)
    {
        if (_game.Strangers.FirstOrDefault(s => s.Id == strangerId) is { } stranger) ShowOrder(_game.TalkTo(stranger));
    }

    private void Attack(int? enemyId)
    {
        if (_game.Enemies.FirstOrDefault(e => e.Id == enemyId) is { } enemy) ShowOrder(_game.Attack(enemy));
    }

    private void SendSquad(Vector2 worldPosition)
    {
        int? enemyId = _world?.FindEnemyAt(worldPosition);
        OrderSquad(squad => _game.Enemies.FirstOrDefault(e => e.Id == enemyId) is { } enemy ? _game.Attack(squad, enemy)
            : IsCampAt(worldPosition) ? _game.AttackCamp(squad)
            : _game.Send(squad, WorldView.ToTile(worldPosition)));
    }

    private void OrderSquad(Func<Squad, OrderResult> order)
    {
        if (_game.Squads.FirstOrDefault(s => s.Id == _squadId) is { } squad) ShowOrder(order(squad));
    }

    private void DismissSquad()
    {
        if (_game.Squads.FirstOrDefault(s => s.Id == _squadId) is { IsProfessional: false } squad) _game.Dismiss(squad);
        Cancel();
    }

    /// <summary>Calls up the militia or sends everyone back to work.</summary>
    private void ToggleAlarm()
    {
        if (_game.IsLost || _game.IsTalking) return;
        Cancel();
        if (_game.Squads.Any(s => s is { IsStanding: false, IsAway: false }))
        {
            foreach (Squad squad in _game.Squads.Where(s => s is { IsStanding: false, IsAway: false }).ToList()) _game.Dismiss(squad);
            _hud.ShowMessage(L.T("All-clear! Everyone returns to work."));
            if (_hud.OpenTab == Tab.Troops) _hud.ToggleTab(Tab.Troops);
        }
        else
        {
            int called = _game.CallMilitia();
            _hud.ShowMessage(called > 0 ? L.F($"Alarm! {called} residents hurry to the fire.") : L.T("Nobody else can fight."));
            // The first squad is selected right away so that it can be sent immediately.
            _squadId = _game.Squads.FirstOrDefault(s => s is { IsStanding: false, IsAway: false })?.Id;
            if (_hud.OpenTab != Tab.Troops) _hud.ToggleTab(Tab.Troops);
        }
        ShowState();
    }

    private void ShowSquad(int id)
    {
        Cancel();
        if (_game.Squads.FirstOrDefault(s => s.Id == id) is not { } squad) return;
        _squadId = id;
        if (_game.GetMembers(squad).FirstOrDefault() is { } member) _camera.JumpTo(WorldView.ToPixel(member.Tile));
        ShowState();
    }

    private void ShowOrder(OrderResult result)
    {
        if (result != OrderResult.Ok) _hud.ShowMessage(Texts.Describe(result));
        ShowState();
    }

    private void ShowPerson(int id)
    {
        Cancel();
        _personId = id;
        if (_game.People.FirstOrDefault(p => p.Id == id) is { } person) _camera.JumpTo(WorldView.ToPixel(person.Tile));
        ShowState();
    }

    private void ShowEnemy(Enemy? enemy)
    {
        if (enemy is null) return;
        Cancel();
        _enemyId = enemy.Id;
        _camera.JumpTo(WorldView.ToPixel(enemy.Tile));
        ShowState();
    }

    private void ShowCamp()
    {
        if (_game.Camp is not { } camp) return;
        Cancel();
        _isCampSelected = true;
        _camera.JumpTo(WorldView.ToPixel(camp.Position));
        ShowState();
    }

    private void ShowEnvoy()
    {
        if (_game.Envoy is { } envoy) ShowPerson(envoy.Id);
    }

    private void ShowMessenger()
    {
        if (_game.Messenger is { } messenger) ShowPerson(messenger.Id);
    }

    private void ShowVillage(int id)
    {
        if (_game.FindNeighbor(id) is { } village) ShowNeighbor(village);
    }

    /// <summary>Jumps to the army marching against the village, or to its capital while it is still gathering.</summary>
    private void ShowArmy()
    {
        if (_game.Invaders.FirstOrDefault(i => i.State == DefenderState.Standing) is { } invader) ShowEnemy(invader);
        else if (_game.Invasion is { } army && _game.FindNeighbor(army.KingdomId) is { } capital) ShowNeighbor(capital);
    }

    /// <summary>Jumps to the army of a kingdom, or to its destination while it is still gathering.</summary>
    private void ShowMarch(Kingdom kingdom)
    {
        if (kingdom.March is not { } march) return;
        if (!march.HasStarted)
        {
            ShowNeighbor(_game.FindNeighbor(march.VillageId)!);
            return;
        }
        ShowColumn(march);
    }

    private void ShowColumn(Column column)
    {
        Cancel();
        _column = column;
        _camera.JumpTo(WorldView.ToPixel(column.Tile));
        ShowState();
    }

    /// <summary>The place under the mouse can be chosen until a click or Esc.</summary>
    private void ChooseSite()
    {
        if (_hud.MapPanel.Visible) ToggleMap();
        Cancel();
        _sitePreview.Start();
        _hud.ShowMessage(L.T("Look for a place far from other villages. The overview map (K) takes you there quickly."), NewsSeconds);
    }

    private void ChoosePlace(Vector2 worldPosition)
    {
        // The preview may be one frame old, so the place directly under the mouse counts.
        _sitePreview.Start();
        _sitePreview.Update(_game, worldPosition, 0);
        if (_sitePreview.Problem != SettleProblem.None) return;
        SettlementPlan? plan = _game.PlanSettlement(_sitePreview.Center);
        if (plan is not null) _sitePreview.Fix();
        ShowSettlement(plan);
    }

    private void PlanSettlement(SettlementPlan? plan)
    {
        Cancel();
        ShowSettlement(plan);
    }

    private void ShowSettlement(SettlementPlan? plan)
    {
        if (plan is null) _hud.ShowMessage(Texts.Describe(SettleProblem.Unreachable));
        _settlement = plan;
        ShowState();
    }

    private void SendSettlers(int count)
    {
        if (_settlement is not { } plan || _game.SendSettlers(plan, count) != SettleProblem.None) return;
        _hud.ShowMessage(L.F($"{Texts.People(count)} set out to found a new home."), NewsSeconds);
        ShowColumn(_game.Settlers.Last(s => s.AreYours));
    }

    /// <summary>Jumps from one army of the war to the next. If none is on the road, the overview map shows the opponents.</summary>
    private void ShowWar()
    {
        List<Kingdom> marching = _game.Kingdoms.Where(k => k.March is { IsWar: true, HasStarted: true }).ToList();
        if (marching.Count > 0) ShowMarch(marching[(marching.FindIndex(k => k.March == _column) + 1) % marching.Count]);
        else ToggleMap();
    }

    /// <summary>Whoever promises help sees the village right away, to plan the way there.</summary>
    private void AnswerMessenger(bool isYes)
    {
        if (_game.Messenger is not { } messenger || !_game.TryAnswerMessenger(isYes))
        {
            ShowState();
            return;
        }
        if (isYes) ShowVillage(messenger.VillageId);
        else Cancel();
        ShowState();
    }

    private void AnswerEnvoy(EnvoyAnswer answer)
    {
        if (_game.TryAnswer(answer))
        {
            if (answer == EnvoyAnswer.Pay) _hud.ShowMessage(L.T("The envoy takes everything. There is peace for a year."), NewsSeconds);
            else if (answer == EnvoyAnswer.Gift) _hud.ShowMessage(L.T("The envoy accepts the gift. They will be back."), NewsSeconds);
            Cancel();
        }
        ShowState();
    }

    /// <summary>Time stops so that the demand can be answered calmly.</summary>
    private void ShowDemand()
    {
        _preview.Stop();
        Deselect();
        _isCampSelected = true;
        SetSpeed(GameSpeed.Paused);
    }

    private void PayBandits()
    {
        if (_game.TryPayBandits()) _hud.ShowMessage(L.T("The bandits take the tribute and leave you alone for now."), NewsSeconds);
        ShowState();
    }

    private void RecruitBandits()
    {
        _hud.ShowMessage(_game.TryRecruitBandits()
            ? L.T("The bandits give up their old life and move to your village!")
            : L.T("The bandits laugh at you. They are coming today!"), NewsSeconds);
        ShowState();
    }

    /// <summary>Stops time while a conversation is going on.</summary>
    private void ToggleTalk()
    {
        _isTalkOpen = _game.IsTalking;
        if (_isTalkOpen)
        {
            Cancel();
            _hud.TalkPanel.Say(Texts.Greeting(_game.TalkPartner!.Kind));
            _camera.JumpTo(WorldView.ToPixel(_game.Leader!.Tile));
            _isPausedForTalk = _clock.Speed != GameSpeed.Paused;
            SetSpeed(GameSpeed.Paused);
        }
        else if (_isPausedForTalk && _clock.Speed == GameSpeed.Paused) SetSpeed(_speedBeforePause);
        ShowState();
    }

    private void AskForWish()
    {
        _game.AskForWish();
        _hud.TalkPanel.Say(Texts.Answer(_game.TalkPartner!.Wish));
        ShowState();
    }

    private void ShareMeal()
    {
        if (_game.TryShareMeal()) _hud.TalkPanel.Say(L.T("Thank you. Nobody has been this kind to me in a long time."));
        ShowState();
    }

    private void MakeOffer(Offer offer)
    {
        string name = _game.TalkPartner!.Person.Name;
        switch (_game.MakeOffer(offer))
        {
            case OfferResult.Accepted: _hud.ShowMessage(L.F($"{name} moves to your village!"), NewsSeconds); break;
            case OfferResult.Declined: _hud.TalkPanel.Say(L.T("That does not convince me yet.")); break;
            case OfferResult.Left: _hud.ShowMessage(L.F($"{name} refuses and moves on."), NewsSeconds); break;
        }
        ShowState();
    }

    private void EndTalk()
    {
        _game.EndTalk();
        ShowState();
    }

    private void SetSpeed(GameSpeed speed)
    {
        if (_game.IsLost) speed = GameSpeed.Paused;
        if (speed == GameSpeed.Paused && _clock.Speed != GameSpeed.Paused) _speedBeforePause = _clock.Speed;
        _clock.Speed = speed;
        ShowState();
    }

    private void TogglePause() =>
        SetSpeed(_clock.Speed == GameSpeed.Paused ? _speedBeforePause : GameSpeed.Paused);

    /// <summary>A lost game must not overwrite the last good save.</summary>
    private void Save() =>
        _hud.ShowMessage(_game.IsLost ? L.T("A lost game is not saved.") : _saves.Quick.TrySave(_game) ?? L.T("Saved"));

    private void SaveInSlot(SaveFile file)
    {
        if (_game.IsLost || file.TrySave(_game) is not { } error)
        {
            Close(_hud.MenuPanel);
            _hud.ShowMessage(_game.IsLost ? L.T("A lost game is not saved.") : L.T("Saved"));
        }
        else _hud.MenuPanel.ShowError(error);
    }

    private static long Season(GameState game) => game.Date.Tick / GameDate.TicksPerSeason;

    /// <summary>At the start of every season and whenever a game is left. Only speaks up if something goes wrong.</summary>
    private void SaveAutomatically()
    {
        if (_isTitle || _game is not { IsLost: false, Date.Tick: > 0 }) return;
        _savedSeason = Season(_game);
        if (_saves.Auto.TrySave(_game) is { } error) _hud.ShowMessage(error);
    }

    private void Load(SaveFile file)
    {
        string? error = file.TryLoad(out GameState? game);
        if (error is not null && _hud.MenuPanel.Visible)
        {
            _hud.MenuPanel.ShowError(error);
            return;
        }
        if (game is not null)
        {
            StartGame(game);
            // Paused, so that players can get their bearings after loading.
            SetSpeed(GameSpeed.Paused);
        }
        _hud.ShowMessage(error ?? L.T("Loaded, the game is paused"));
    }

    private void CenterOnVillage()
    {
        if (_world is not null) _camera.JumpTo(_world.StartPixel);
    }

    private static string? GetOption(string name)
    {
        string prefix = $"--{name}=";
        foreach (string argument in OS.GetCmdlineUserArgs())
        {
            if (argument.StartsWith(prefix, StringComparison.Ordinal)) return argument[prefix.Length..];
        }
        return null;
    }

    private async void SaveScreenshotAndQuit(string path)
    {
        for (int i = 0; i < 5; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        Error error = GetViewport().GetTexture().GetImage().SavePng(path);
        if (error != Error.Ok) GD.PushError($"The picture could not be saved: {error}");
        GetTree().Quit(error == Error.Ok ? 0 : 1);
    }
}
