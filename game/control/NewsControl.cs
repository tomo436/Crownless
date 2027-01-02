using System;
using System.Collections.Generic;
using System.Linq;
using Crownless.Simulation;
using Crownless.Simulation.Time;

namespace Crownless;

/// <summary>Announces what happens, keeps it for the chronicle and opens what requires a decision.</summary>
public sealed class NewsControl
{
    /// <summary>How much the chronicle remembers.</summary>
    private const int MaxLog = 60;

    private readonly Session _session;
    private readonly Navigator _navigator;
    private readonly MenuControl _menu;
    private readonly CampaignControl _campaigns;
    private readonly CampControl _camp;

    /// <summary>What was reported in this game so far. Kept as news, so that it can be shown in another language.</summary>
    private readonly List<(GameDate Date, News News)> _log = [];

    public NewsControl(Session session, Navigator navigator, MenuControl menu, CampaignControl campaigns, CampControl camp)
    {
        _session = session;
        _navigator = navigator;
        _menu = menu;
        _campaigns = campaigns;
        _camp = camp;
        session.NewsArrived += Show;
        session.Started += Clear;
    }

    public void ShowLog() => _session.Hud.ChronicleTab.ShowEntries(_log.Select(e => (L.F($"Year {e.Date.Year}, {Texts.Name(e.Date.Season)}, day {e.Date.DayOfSeason} of {GameDate.DaysPerSeason}"), Texts.Describe(e.News))).ToList());

    private void Clear()
    {
        _session.Hud.EndPanel.Cause = "";
        _log.Clear();
        ShowLog();
    }

    private void Show(IReadOnlyList<News> news)
    {
        if (news.Count == 0) return;
        _log.AddRange(news.Select(n => (_session.Game.Date, n)));
        _log.RemoveRange(0, Math.Max(0, _log.Count - MaxLog));
        ShowLog();
        foreach (News item in news)
        {
            _session.Hud.ShowNews(Texts.Describe(item));
            React(item);
        }
    }

    /// <summary>Time stops for everything that requires a decision.</summary>
    private void React(News item)
    {
        GameState game = _session.Game;
        switch (item)
        {
            case TributeDemanded:
                _camp.ShowDemand();
                break;
            case EnvoyArrived:
                _session.Pause();
                _navigator.ShowEnvoy();
                break;
            case HelpRequested or AllianceOffered:
                _session.Pause();
                _navigator.ShowMessenger();
                break;
            case InvasionArrived:
                _session.Pause();
                _navigator.ShowArmy();
                break;
            case GoalReached goal:
                _menu.ShowGoals(goal.Goal);
                break;
            case BecameVassal:
                _session.Pause();
                _navigator.ShowLord();
                break;
            case VillageDefeated defeat when game.Neighbors.FirstOrDefault(n => n.Name == defeat.Village)?.Battle is { } battle:
                _campaigns.ShowVictory(game.FindCampaign(battle.CampaignId));
                break;
            case RevoltStarted revolt when game.Neighbors.FirstOrDefault(n => n.Name == revolt.Village) is { } rebels:
                _session.Pause();
                _navigator.ShowNeighbor(rebels);
                break;
            case ResidentDied { WasLeader: true }:
                _session.Hud.EndPanel.Cause = Texts.Describe(item);
                break;
        }
    }
}
