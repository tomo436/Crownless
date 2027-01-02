using System;
using System.Collections.Generic;
using Crownless.Simulation;
using Crownless.Simulation.People;
using Crownless.Simulation.Time;
using Crownless.Simulation.World;
using Godot;

namespace Crownless;

/// <summary>The running game together with everything that shows it. All controls share it.</summary>
/// <param name="root">The world is added to this node.</param>
public sealed class Session(Node root)
{
    private GameSpeed _speedBeforePause = GameSpeed.Normal;
    private bool _isPausedForChoice;

    public GameState Game { get; private set; } = null!;
    public WorldView World { get; private set; } = null!;
    public Hud Hud { get; set; } = null!;
    public TickClock Clock { get; } = new();
    public GameCamera Camera { get; } = new();
    public Audio Audio { get; } = new();
    public BuildPreview BuildPreview { get; } = new();
    public SettlementPreview SitePreview { get; } = new();
    public Selection Selection { get; private set; } = new();

    /// <summary>The main menu is open, the village behind it is only for show.</summary>
    public bool IsTitle { get; set; }

    public bool IsPaused => Clock.Speed == GameSpeed.Paused;

    /// <summary>Something is selected or about to be placed, which Esc cancels first.</summary>
    public bool HasSelection => BuildPreview.Kind is not null || SitePreview.IsChoosing || !Selection.IsEmpty;

    /// <summary>Another game was started or loaded and is about to be shown.</summary>
    public event Action? Started;

    /// <summary>Not for the village behind the main menu.</summary>
    public event Action<IReadOnlyList<News>>? NewsArrived;

    public void Start(GameState game)
    {
        Game = game;
        if (IsTitle) Camera.SetZoomLevel(GameCamera.DefaultZoomLevel);
        IsTitle = false;
        _isPausedForChoice = false;
        Started?.Invoke();
        Deselect();
        BuildPreview.Stop();
        World?.QueueFree();
        World = new WorldView(game.Map);
        root.AddChild(World);
        Camera.SetBounds(World.PixelSize);
        CenterOnVillage();
        ShowState();
    }

    public void ShowState()
    {
        World.ShowState(Game, Selection);
        IReadOnlyList<News> news = Game.TakeNews();
        if (!IsTitle)
        {
            Audio.Play(news);
            NewsArrived?.Invoke(news);
        }
        Hud.ShowState(Game, Clock.Speed, BuildPreview.Kind, Selection);
        Hud.IsTitle = IsTitle;
    }

    /// <summary>Shows what came of an order. Only problems need words.</summary>
    public void ShowOrder(OrderResult result)
    {
        if (result != OrderResult.Ok) Hud.ShowMessage(Texts.Describe(result));
        ShowState();
    }

    public void Deselect()
    {
        Selection = new Selection();
        SitePreview.Stop();
    }

    /// <summary>Ends whatever is selected or about to be placed.</summary>
    public void Cancel()
    {
        BuildPreview.Stop();
        Deselect();
        ShowState();
    }

    public void JumpTo(TilePos tile) => Camera.JumpTo(WorldView.ToPixel(tile));

    public void CenterOnVillage() => Camera.JumpTo(World.StartPixel);

    public void SetSpeed(GameSpeed speed)
    {
        if (Game.IsLost) speed = GameSpeed.Paused;
        if (speed == GameSpeed.Paused && !IsPaused) _speedBeforePause = Clock.Speed;
        Clock.Speed = speed;
        ShowState();
    }

    public void Pause() => SetSpeed(GameSpeed.Paused);

    /// <summary>Goes on as fast as before the pause.</summary>
    public void Resume()
    {
        if (IsPaused) SetSpeed(_speedBeforePause);
    }

    public void TogglePause()
    {
        if (IsPaused) Resume();
        else Pause();
    }

    /// <summary>Stops time for a panel that covers the game, until <see cref="Close"/>.</summary>
    public void PauseForChoice()
    {
        if (IsPaused) return;
        _isPausedForChoice = true;
        Pause();
    }

    /// <summary>Hides a panel that covers the game, and lets time go on if it stopped for it.</summary>
    /// <returns>False if it was not open.</returns>
    public bool Close(Control panel)
    {
        if (!panel.Visible) return false;
        panel.Visible = false;
        if (_isPausedForChoice) Resume();
        _isPausedForChoice = false;
        return true;
    }
}
