using System;
using System.Collections.Generic;
using System.Linq;
using Crownless.Simulation;
using Crownless.Simulation.Combat;
using Crownless.Simulation.Neighbors;
using Crownless.Simulation.Time;
using Crownless.Simulation.World;
using Crownless.Sound;
using Godot;

namespace Crownless;

/// <summary>
/// Entry point of the game: puts everything together, lets time pass and passes on mouse and keys. What players can do is in the controls.
/// Options after "--" for testing: --seed=123, --home=snow or desert, --tick=9000 to simulate ahead, --zoom=0 to 7, --map=1 for the overview map,
/// --save=path.json for another save game, --screenshot=path.png to take a picture and quit, --language=de for another language.
/// </summary>
public partial class Main : Node2D
{
    /// <summary>Options that skip the main menu.</summary>
    private static readonly string[] DirectStart = ["seed", "home", "tick", "map", "screenshot"];

    /// <summary>If the mouse moves fewer pixels than this, it was a click and not a drag.</summary>
    private const float ClickTolerance = 6;

    /// <summary>Forces a language for tests. Otherwise the game uses the one the player chose.</summary>
    [Export]
    public string Language { get; set; } = "";

    private Session _session = null!;
    private Navigator _navigator = null!;
    private SaveControl _saves = null!;
    private MenuControl _menu = null!;
    private BuildControl _building = null!;
    private SettlingControl _settling = null!;
    private SquadControl _squads = null!;
    private LeaderControl _leader = null!;
    private NewsControl _news = null!;
    private IControl[] _controls = [];
    private Vector2 _mousePosition;
    private Vector2 _rightPressPosition;

    public override void _Ready()
    {
        if (GetOption("language") is { } language) Language = language;
        Settings.IsTemporary = Language.Length > 0;
        Settings.Load();
        L.Use(Language.Length > 0 ? Language : Settings.Language);
        MenuControl.ApplyFullscreen();
        Style.Apply();

        _session = new Session(this);
        AddChild(_session.Audio);
        AddChild(_session.Camera);
        AddChild(_session.BuildPreview);
        AddChild(_session.SitePreview);
        CreateControls();
        CreateHud();
        Ui.ButtonPressed += PlayClick;

        // Whoever asks for a certain world wants to play it at once.
        if (DirectStart.Any(o => GetOption(o) is not null)) _session.Start(CreateRequestedGame());
        else _menu.OpenTitle();

        if (int.TryParse(GetOption("zoom"), out int zoom)) _session.Camera.SetZoomLevel(zoom);
        if (GetOption("map") is not null) _navigator.ToggleMap();
        if (GetOption("screenshot") is { } path) SaveScreenshotAndQuit(path);
    }

    private void CreateControls()
    {
        _navigator = new Navigator(_session);
        _saves = new SaveControl(_session, new SaveStore(GetOption("save") ?? SaveStore.DefaultPath));
        _menu = new MenuControl(_session, _saves);
        _building = new BuildControl(_session);
        _settling = new SettlingControl(_session, _navigator);
        _squads = new SquadControl(_session, _navigator);
        _leader = new LeaderControl(_session, _navigator);
        var campaigns = new CampaignControl(_session, _navigator, _squads);
        var camp = new CampControl(_session);
        _news = new NewsControl(_session, _navigator, _menu, campaigns, camp);
        _controls = [_navigator, _saves, _menu, _building, _settling, _squads, _leader, campaigns, camp, new TradeControl(_session), new RealmControl(_session, _navigator)];
    }

    private void CreateHud()
    {
        var hud = new Hud();
        hud.SpeedChosen += _session.SetSpeed;
        hud.TabChosen += ToggleTab;
        hud.MenuPanel.LanguageChosen += SwitchLanguage;
        foreach (IControl control in _controls) control.Connect(hud);
        AddChild(hud);
        _session.Hud = hud;
    }

    /// <summary>The world described by the options.</summary>
    private static GameState CreateRequestedGame()
    {
        Biome home = Enum.TryParse(GetOption("home"), ignoreCase: true, out Biome chosen) ? chosen : Biome.Grassland;
        GameState game = GameState.NewGame(int.TryParse(GetOption("seed"), out int seed) ? seed : MenuControl.RandomSeed(), home);
        if (int.TryParse(GetOption("tick"), out int ticks))
        {
            for (int i = 0; i < ticks; i++) game.Advance();
        }
        return game;
    }

    /// <summary>Texts are set when a panel is created, so all of them are created anew.</summary>
    private void SwitchLanguage()
    {
        L.Use(L.Language == L.German ? L.English : L.German);
        Settings.SetLanguage(L.Language);
        Hud old = _session.Hud;
        CreateHud();
        _session.Hud.ToggleTab(old.OpenTab);
        _news.ShowLog();
        _leader.Greet();
        if (old.MenuPanel.Visible) _session.Hud.MenuPanel.Open(_saves.Store, _session.IsTitle, old.MenuPanel.Page);
        old.QueueFree();
        _session.ShowState();
    }

    public override void _Process(double delta)
    {
        GameState game = _session.Game;
        TickClock clock = _session.Clock;
        WorldTime.Advance(delta, _session.IsPaused);
        int ticks = clock.Advance(delta);
        for (int i = 0; i < ticks && !game.IsLost; i++) game.Advance();
        if (ticks > 0) _session.ShowState();
        IReadOnlyList<Blow> blows = game.TakeBlows();
        _session.World.ShowBlows(game, blows);
        PlaySounds(blows, delta);
        if (game.IsLost && !_session.IsPaused) _session.Pause();
        _saves.SaveEverySeason();
        _leader.UpdateTalk();
        // In every frame, so that the figures also move smoothly between ticks.
        _session.World.ShowCreatures(game, clock.TickFraction, _session.Selection);
        _session.World.ShowLife(game, clock.TickFraction, clock.Speed, delta);
        _session.Hud.ShowAir(game, game.Map.GetBiome(CenterTile), !_session.IsPaused);
        _session.Hud.MapPanel.ShowState(game, _session.Camera.VisibleWorld);
        ShowPreview(delta);
    }

    private TilePos CenterTile
    {
        get
        {
            TilePos center = WorldView.ToTile(_session.Camera.VisibleWorld.GetCenter());
            return new TilePos(Math.Clamp(center.X, 0, _session.Game.Map.Width - 1), Math.Clamp(center.Y, 0, _session.Game.Map.Height - 1));
        }
    }

    private void PlayClick() => _session.Audio.Play(Effect.Click);

    public override void _ExitTree() => Ui.ButtonPressed -= PlayClick;

    private void PlaySounds(IReadOnlyList<Blow> blows, double delta)
    {
        Rect2 visible = _session.Camera.VisibleWorld;
        _session.Audio.Update(_session.Game, visible, !_session.IsPaused, delta);
        List<Blow> seen = blows.Where(b => visible.HasPoint(WorldView.ToPixel(b.To))).ToList();
        if (seen.Any(b => b.IsArrow)) _session.Audio.Play(Effect.Arrow);
        if (seen.Any(b => !b.IsArrow)) _session.Audio.Play(Effect.Blades);
    }

    /// <summary>Shows what would be placed under the mouse, and why it may not stand there.</summary>
    private void ShowPreview(double delta)
    {
        BuildPreview building = _session.BuildPreview;
        SettlementPreview site = _session.SitePreview;
        Vector2 mouse = _session.Camera.ToWorld(_mousePosition);
        building.Update(_session.Game, mouse, delta);
        site.Update(_session.Game, mouse, delta);
        _session.Hud.ShowHint(building.Kind is not null ? Texts.Describe(building.Result) : !site.IsChoosing ? ""
            : site.Problem == SettleProblem.None ? L.T("Click to found the village here, Esc to cancel") : Texts.Describe(site.Problem));
    }

    public override void _Input(InputEvent @event)
    {
        if (@event is InputEventMouse mouse) _mousePosition = mouse.Position;
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is not InputEventMouseButton click) return;

        Vector2 place = _session.Camera.ToWorld(click.Position);
        switch (click)
        {
            case { ButtonIndex: MouseButton.Left, Pressed: true }:
                if (_session.BuildPreview.Kind is { } kind) _building.Build(kind, place);
                else if (_session.SitePreview.IsChoosing) _settling.ChoosePlace(place);
                else _navigator.Select(place);
                break;
            case { ButtonIndex: MouseButton.Right, Pressed: true }:
                _rightPressPosition = click.Position;
                break;
            case { ButtonIndex: MouseButton.Right } when click.Position.DistanceTo(_rightPressPosition) < ClickTolerance:
                if (_session.BuildPreview.Kind is not null || _session.SitePreview.IsChoosing) _session.Cancel();
                else if (_squads.SelectedSquad is not null) _squads.Send(place);
                else _leader.Send(place);
                break;
        }
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Echo: false } key) return;

        Hud hud = _session.Hud;
        if (hud.MenuPanel.Visible && !hud.NewGamePanel.Visible)
        {
            if (key.Keycode == Key.Escape && !hud.MenuPanel.GoBack() && !_session.IsTitle) _menu.ToggleMenu();
            return;
        }
        switch (key.Keycode)
        {
            case Key.Space: _session.TogglePause(); break;
            case Key.Key1: _session.SetSpeed(GameSpeed.Normal); break;
            case Key.Key2: _session.SetSpeed(GameSpeed.Fast); break;
            case Key.Key3: _session.SetSpeed(GameSpeed.VeryFast); break;
            case Key.M: _squads.ToggleAlarm(); break;
            case Key.K: _navigator.ToggleMap(); break;
            case Key.B: ToggleTab(Tab.Build); break;
            case Key.V: ToggleTab(Tab.Village); break;
            case Key.T: ToggleTab(Tab.Troops); break;
            case Key.R: ToggleTab(Tab.Realm); break;
            case Key.C: ToggleTab(Tab.Chronicle); break;
            case Key.G: _menu.ToggleGoals(); break;
            case Key.H: _session.CenterOnVillage(); break;
            case Key.Escape when hud.NewGamePanel.Visible: _menu.ChooseNewWorld(); break;
            case Key.Escape when hud.GoalsPanel.Visible: _menu.ToggleGoals(); break;
            case Key.Escape when hud.MapPanel.Visible: _navigator.ToggleMap(); break;
            case Key.Escape when _session.HasSelection: _session.Cancel(); break;
            case Key.Escape when hud.OpenTab is { } tab: ToggleTab(tab); break;
            case Key.Escape: _menu.ToggleMenu(); break;
            case Key.F5: _saves.SaveQuick(); break;
            case Key.F9: _saves.LoadQuick(); break;
            case Key.N: _menu.ChooseNewWorld(); break;
        }
    }

    private void ToggleTab(Tab tab)
    {
        if (_session.IsTitle) return;
        _session.Hud.ToggleTab(tab);
        _session.ShowState();
    }

    public override void _Notification(int what)
    {
        // The window is about to close.
        if (what == NotificationWMCloseRequest) _saves.SaveAutomatically();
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
