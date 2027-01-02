using System;
using Crownless.Simulation;
using Crownless.Simulation.Time;
using Crownless.Simulation.Victory;
using Crownless.Simulation.World;
using Godot;

namespace Crownless;

/// <summary>The panels that cover the game: main menu, choice of a new world and goals. Time stands still meanwhile.</summary>
public sealed class MenuControl : IControl
{
    private const int MaxRandomSeed = 1_000_000;

    /// <summary>The main menu shows more of the surroundings.</summary>
    private const int TitleZoom = 3;

    private readonly Session _session;
    private readonly SaveControl _saves;

    public MenuControl(Session session, SaveControl saves)
    {
        _session = session;
        _saves = saves;
        session.Started += () => Hud.MenuPanel.Visible = Hud.GoalsPanel.Visible = false;
    }

    private Hud Hud => _session.Hud;

    public void Connect(Hud hud)
    {
        hud.MenuChosen += ToggleMenu;
        hud.MenuPanel.CloseChosen += ToggleMenu;
        hud.MenuPanel.NewGameChosen += ChooseNewWorld;
        hud.MenuPanel.TitleChosen += OpenTitle;
        hud.MenuPanel.QuitChosen += Quit;
        hud.MenuPanel.FullscreenToggled += () =>
        {
            Settings.SetFullscreen(!Settings.IsFullscreen);
            ApplyFullscreen();
        };
        hud.MenuPanel.VolumeChanged += Audio.ApplyVolumes;
        hud.EndPanel.NewGameChosen += ChooseNewWorld;
        hud.NewGamePanel.CloseChosen += ChooseNewWorld;
        hud.NewGamePanel.StartChosen += StartNewWorld;
        hud.GoalsChosen += ToggleGoals;
        hud.GoalsPanel.CloseChosen += ToggleGoals;
    }

    public static int RandomSeed() => Random.Shared.Next(MaxRandomSeed);

    public static void ApplyFullscreen()
    {
        if (Settings.IsTemporary) return;
        DisplayServer.WindowSetMode(Settings.IsFullscreen ? DisplayServer.WindowMode.Fullscreen : DisplayServer.WindowMode.Windowed);
    }

    public void ToggleMenu()
    {
        if (_session.Close(Hud.MenuPanel)) return;
        _session.PauseForChoice();
        Hud.MenuPanel.Open(_saves.Store, isTitle: false);
    }

    /// <summary>Leaves the game and shows the main menu in front of a small village.</summary>
    public void OpenTitle()
    {
        _saves.SaveAutomatically();
        _session.Start(GameState.NewGame(RandomSeed()));
        _session.IsTitle = true;
        _session.SetSpeed(GameSpeed.Normal);
        _session.Camera.SetZoomLevel(TitleZoom);
        Hud.MenuPanel.Open(_saves.Store, isTitle: true);
    }

    /// <summary>Opens or closes the choice of a homeland.</summary>
    public void ChooseNewWorld()
    {
        // The menu below it stays open.
        if (Hud.MenuPanel.Visible)
        {
            if (Hud.NewGamePanel.Visible) Hud.NewGamePanel.Visible = false;
            else Hud.NewGamePanel.Open();
            return;
        }
        if (_session.Close(Hud.NewGamePanel)) return;
        _session.PauseForChoice();
        Hud.NewGamePanel.Open();
    }

    public void ToggleGoals()
    {
        if (!_session.Close(Hud.GoalsPanel)) ShowGoals(null);
    }

    /// <param name="reached">The goal to celebrate, or null.</param>
    public void ShowGoals(VictoryGoal? reached)
    {
        _session.PauseForChoice();
        Hud.GoalsPanel.Open(_session.Game, reached);
    }

    private void StartNewWorld(Biome home, bool hasDisasters, int? seed)
    {
        _saves.SaveAutomatically();
        Hud.NewGamePanel.Visible = false;
        _session.Start(GameState.NewGame(seed ?? RandomSeed(), home, hasDisasters));
        _session.SetSpeed(GameSpeed.Normal);
    }

    private void Quit()
    {
        _saves.SaveAutomatically();
        Hud.GetTree().Quit();
    }
}
