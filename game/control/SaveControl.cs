using Crownless.Simulation;
using Crownless.Simulation.Time;

namespace Crownless;

/// <summary>Saves and loads, by hand and automatically.</summary>
public sealed class SaveControl : IControl
{
    private readonly Session _session;

    /// <summary>Seasons since the start of the game when it was last saved automatically.</summary>
    private long _savedSeason;

    public SaveControl(Session session, SaveStore store)
    {
        _session = session;
        Store = store;
        session.Started += () => _savedSeason = CurrentSeason;
    }

    public SaveStore Store { get; }

    private long CurrentSeason => _session.Game.Date.Tick / GameDate.TicksPerSeason;

    public void Connect(Hud hud)
    {
        hud.MenuPanel.SaveChosen += SaveInSlot;
        hud.MenuPanel.LoadChosen += Load;
        hud.EndPanel.LoadChosen += LoadQuick;
    }

    /// <summary>A lost game must not overwrite the last good save.</summary>
    public void SaveQuick() =>
        _session.Hud.ShowMessage(_session.Game.IsLost ? L.T("A lost game is not saved.") : Store.Quick.TrySave(_session.Game) ?? L.T("Saved"));

    public void LoadQuick() => Load(Store.Quick);

    /// <summary>To be called all the time, saves at the start of every season.</summary>
    public void SaveEverySeason()
    {
        if (!_session.IsTitle && CurrentSeason != _savedSeason) SaveAutomatically();
    }

    /// <summary>At the start of every season and whenever a game is left. Only speaks up if something goes wrong.</summary>
    public void SaveAutomatically()
    {
        if (_session.IsTitle || _session.Game is not { IsLost: false, Date.Tick: > 0 }) return;
        _savedSeason = CurrentSeason;
        if (Store.Auto.TrySave(_session.Game) is { } error) _session.Hud.ShowMessage(error);
    }

    private void SaveInSlot(SaveFile file)
    {
        if (_session.Game.IsLost || file.TrySave(_session.Game) is not { } error)
        {
            _session.Close(_session.Hud.MenuPanel);
            _session.Hud.ShowMessage(_session.Game.IsLost ? L.T("A lost game is not saved.") : L.T("Saved"));
        }
        else _session.Hud.MenuPanel.ShowError(error);
    }

    private void Load(SaveFile file)
    {
        string? error = file.TryLoad(out GameState? game);
        if (error is not null && _session.Hud.MenuPanel.Visible)
        {
            _session.Hud.MenuPanel.ShowError(error);
            return;
        }
        if (game is not null)
        {
            _session.Start(game);
            // Paused, so that players can get their bearings after loading.
            _session.Pause();
        }
        _session.Hud.ShowMessage(error ?? L.T("Loaded, the game is paused"));
    }
}
