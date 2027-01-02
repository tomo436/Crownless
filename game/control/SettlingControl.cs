using System.Linq;
using Crownless.Simulation.Neighbors;
using Godot;

namespace Crownless;

/// <summary>Founds daughter villages: choosing a place, planning and sending the settlers.</summary>
public sealed class SettlingControl(Session session, Navigator navigator) : IControl
{
    public void Connect(Hud hud)
    {
        hud.MapPanel.SettlingChosen += ChooseSite;
        hud.NeighborPanel.ResettlingChosen += PlanResettling;
        hud.SettlerPanel.SendChosen += Send;
        hud.SettlerPanel.CloseChosen += session.Cancel;
        hud.SettlerPanel.Changed += session.ShowState;
    }

    /// <summary>Takes the place under the mouse, if a village can stand there.</summary>
    public void ChoosePlace(Vector2 worldPosition)
    {
        // The preview may be one frame old, so the place directly under the mouse counts.
        session.SitePreview.Start();
        session.SitePreview.Update(session.Game, worldPosition, 0);
        if (session.SitePreview.Problem != SettleProblem.None) return;
        SettlementPlan? plan = session.Game.PlanSettlement(session.SitePreview.Center);
        if (plan is not null) session.SitePreview.Fix();
        ShowPlan(plan);
    }

    /// <summary>The place under the mouse can be chosen until a click or Esc.</summary>
    private void ChooseSite()
    {
        if (session.Hud.MapPanel.Visible) navigator.ToggleMap();
        session.Cancel();
        session.SitePreview.Start();
        session.Hud.ShowNews(L.T("Look for a place far from other villages. The overview map (K) takes you there quickly."));
    }

    private void PlanResettling()
    {
        if (session.Game.FindNeighbor(session.Selection.NeighborId ?? 0) is not { } ruin) return;
        SettlementPlan? plan = session.Game.PlanSettlement(ruin);
        session.Cancel();
        ShowPlan(plan);
    }

    private void ShowPlan(SettlementPlan? plan)
    {
        if (plan is null) session.Hud.ShowMessage(Texts.Describe(SettleProblem.Unreachable));
        session.Selection.Settlement = plan;
        session.ShowState();
    }

    private void Send(int count)
    {
        if (session.Selection.Settlement is not { } plan || session.Game.SendSettlers(plan, count) != SettleProblem.None) return;
        session.Hud.ShowNews(L.F($"{Texts.People(count)} set out to found a new home."));
        navigator.ShowColumn(session.Game.Settlers.Last(s => s.AreYours));
    }
}
