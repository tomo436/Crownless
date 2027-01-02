using System.Collections.Generic;
using System.Linq;
using Crownless.Simulation;
using Crownless.Simulation.Combat;

namespace Crownless;

/// <summary>Campaigns against other villages, from planning to the fate of the village and its captives.</summary>
public sealed class CampaignControl(Session session, Navigator navigator, SquadControl squads) : IControl
{
    private GameState Game => session.Game;

    /// <summary>The campaign of the selected squad.</summary>
    private Campaign? SelectedCampaign => squads.SelectedSquad is { } squad ? Game.FindCampaign(squad.CampaignId) : null;

    private Captive? SelectedCaptive => Game.Captives.FirstOrDefault(c => c.Id == session.Selection.PersonId);

    public void Connect(Hud hud)
    {
        hud.NeighborPanel.CampaignChosen += () => Plan(session.Selection.NeighborId);
        hud.RealmPanel.StationChosen += () => Plan(navigator.SelectedVassal?.Id);
        hud.CampaignPanel.SendChosen += Send;
        hud.CampaignPanel.CloseChosen += session.Cancel;
        hud.SquadPanel.EndCampaignChosen += End;
        hud.SquadPanel.AttackChosen += AttackVillage;
        hud.SquadPanel.SettleChosen += () => ShowVictory(SelectedCampaign);
        hud.BattlePanel.DecisionMade += Settle;
        hud.CaptivePanel.ReleaseChosen += ReleaseCaptive;
        hud.CaptivePanel.RansomChosen += RansomCaptive;
        hud.CaptivePanel.PersuadeChosen += PersuadeCaptive;
    }

    /// <summary>Time stops so that the decision can be made calmly.</summary>
    public void ShowVictory(Campaign? campaign)
    {
        if (campaign is null) return;
        session.BuildPreview.Stop();
        session.Deselect();
        session.Selection.SettledCampaignId = campaign.Id;
        session.Pause();
    }

    private void Plan(int? target)
    {
        session.Cancel();
        session.Selection.CampaignTargetId = target;
        session.ShowState();
    }

    private void Send(IReadOnlyCollection<int> squadIds)
    {
        if (session.Selection.CampaignTargetId is not { } id || Game.FindNeighbor(id) is not { } target) return;
        CampaignProblem problem = Game.SendCampaign(target, squadIds);
        session.Hud.ShowMessage(problem == CampaignProblem.None ? L.T("The squads are gathering at the storage and packing provisions.") : Texts.Describe(problem));
        if (problem == CampaignProblem.None) navigator.ShowSquad(squadIds.First());
        else session.ShowState();
    }

    /// <summary>Cancels the campaign of the selected squad or calls it home.</summary>
    private void End()
    {
        if (SelectedCampaign is { } campaign) Game.TryEnd(campaign);
        session.ShowState();
    }

    private void AttackVillage()
    {
        if (SelectedCampaign is { } campaign) session.ShowOrder(Game.AttackVillage(campaign));
    }

    private void Settle(Settlement settlement, bool takesCaptives)
    {
        if (Game.FindCampaign(session.Selection.SettledCampaignId ?? 0) is not { } campaign || !Game.TrySettle(campaign, settlement, takesCaptives)) return;
        if (settlement == Settlement.Subjugate)
        {
            // Time keeps standing still so that the tribute can be set right away.
            navigator.ShowRealm(campaign.NeighborId);
            return;
        }
        session.Cancel();
        session.Resume();
    }

    private void ReleaseCaptive()
    {
        if (SelectedCaptive is { } captive && Game.TryRelease(captive)) session.Hud.ShowNews(L.F($"{captive.Person.Name} thanks you and goes home."));
        session.Cancel();
    }

    private void RansomCaptive()
    {
        if (SelectedCaptive is not { } captive) return;
        int price = Game.GetRansom(captive);
        if (!Game.TryRansom(captive)) return;
        session.Hud.ShowNews(captive.IsOurs ? L.F($"{captive.Person.Name} is free and heads home.") : L.F($"{captive.Person.Name} returns home. You receive {price} gold."));
        session.ShowState();
    }

    private void PersuadeCaptive()
    {
        if (SelectedCaptive is not { } captive) return;
        session.Hud.ShowNews(Game.TryPersuade(captive) ? L.F($"{captive.Person.Name} stays and moves to your village!") : L.F($"{captive.Person.Name} does not want to stay with you."));
        session.ShowState();
    }
}
