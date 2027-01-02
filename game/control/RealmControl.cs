using Crownless.Simulation;
using Crownless.Simulation.Neighbors;
using Crownless.Simulation.Realms;

namespace Crownless;

/// <summary>Politics: vassals, tribute, alliances, your own lord, envoys and messengers.</summary>
public sealed class RealmControl(Session session, Navigator navigator) : IControl
{
    private GameState Game => session.Game;

    private Neighbor? SelectedVillage => Game.FindNeighbor(session.Selection.NeighborId ?? 0);

    public void Connect(Hud hud)
    {
        hud.NeighborPanel.QuestionAsked += session.ShowState;
        hud.NeighborPanel.NegotiationChosen += Negotiate;
        hud.NeighborPanel.AllianceChosen += OfferAlliance;
        hud.NeighborPanel.BreakChosen += BreakAlliance;
        hud.NeighborPanel.TributeChosen += () => navigator.ShowRealm(session.Selection.NeighborId ?? 0);

        hud.RealmPanel.QuestionAsked += session.ShowState;
        hud.RealmPanel.VassalChosen += navigator.ShowRealm;
        hud.RealmPanel.TributeChosen += SetTribute;
        hud.RealmPanel.RenameChosen += Rename;
        hud.RealmPanel.ReleaseChosen += ReleaseVassal;
        hud.RealmPanel.JumpChosen += () =>
        {
            if (navigator.SelectedVassal is { } vassal) navigator.ShowNeighbor(vassal);
        };

        hud.LordPanel.QuestionAsked += session.ShowState;
        hud.LordPanel.JumpChosen += () =>
        {
            if (Game.Lord is { } lord) navigator.ShowVillage(lord.KingdomId);
        };
        hud.LordPanel.RansomChosen += () =>
        {
            Game.TryBuyFreedom();
            session.ShowState();
        };
        hud.LordPanel.RevoltChosen += () =>
        {
            Game.TryRevolt();
            session.ShowState();
        };

        hud.EnvoyPanel.QuestionAsked += session.ShowState;
        hud.EnvoyPanel.AnswerChosen += AnswerEnvoy;
        hud.MessengerPanel.AnswerChosen += AnswerMessenger;
    }

    /// <summary>The leader asks the village they are standing in to submit.</summary>
    private void Negotiate()
    {
        if (SelectedVillage is not { } village) return;
        if (Game.TryNegotiate(village))
        {
            session.Pause();
            navigator.ShowRealm(village.Id);
            return;
        }
        session.Hud.ShowNews(L.F($"{village.Name} wants to stay free."));
        session.ShowState();
    }

    /// <summary>The leader offers an alliance to the village they are standing in.</summary>
    private void OfferAlliance()
    {
        if (SelectedVillage is not { } village) return;
        if (!Game.TryAlly(village)) session.Hud.ShowNews(L.F($"{village.Name} does not want an alliance."));
        session.ShowState();
    }

    private void BreakAlliance()
    {
        if (SelectedVillage is { } village) Game.TryBreakAlliance(village);
        session.ShowState();
    }

    private void SetTribute(TributeLevel gold, TributeLevel goods, TributeLevel troops)
    {
        if (navigator.SelectedVassal is { } vassal) Game.SetTribute(vassal, gold, goods, troops);
        session.ShowState();
    }

    private void Rename(string name, int color)
    {
        if (!Game.TryRenameRealm(name, color)) session.Hud.ShowMessage(L.T("Your realm needs a name."));
        session.ShowState();
    }

    private void ReleaseVassal()
    {
        if (navigator.SelectedVassal is { } vassal && Game.TryReleaseVassal(vassal)) session.Hud.ShowNews(L.F($"{vassal.Name} is free again and thanks you."));
        session.ShowState();
    }

    private void AnswerEnvoy(EnvoyAnswer answer)
    {
        if (Game.TryAnswer(answer))
        {
            if (answer == EnvoyAnswer.Pay) session.Hud.ShowNews(L.T("The envoy takes everything. There is peace for a year."));
            else if (answer == EnvoyAnswer.Gift) session.Hud.ShowNews(L.T("The envoy accepts the gift. They will be back."));
            session.Cancel();
        }
        session.ShowState();
    }

    /// <summary>Whoever promises help sees the village right away, to plan the way there.</summary>
    private void AnswerMessenger(bool isYes)
    {
        if (Game.Messenger is { } messenger && Game.TryAnswerMessenger(isYes))
        {
            if (isYes) navigator.ShowVillage(messenger.VillageId);
            else session.Cancel();
        }
        session.ShowState();
    }
}
