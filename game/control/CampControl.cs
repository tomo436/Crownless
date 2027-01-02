namespace Crownless;

/// <summary>Deals with the bandits and their camp.</summary>
public sealed class CampControl(Session session) : IControl
{
    public void Connect(Hud hud)
    {
        hud.CampPanel.PayChosen += Pay;
        hud.CampPanel.RecruitChosen += Recruit;
        hud.CampPanel.AttackChosen += () => session.ShowOrder(session.Game.AttackCamp());
    }

    /// <summary>Time stops so that the demand can be answered calmly.</summary>
    public void ShowDemand()
    {
        session.BuildPreview.Stop();
        session.Deselect();
        session.Selection.IsCamp = true;
        session.Pause();
    }

    private void Pay()
    {
        if (session.Game.TryPayBandits()) session.Hud.ShowNews(L.T("The bandits take the tribute and leave you alone for now."));
        session.ShowState();
    }

    private void Recruit()
    {
        session.Hud.ShowNews(session.Game.TryRecruitBandits()
            ? L.T("The bandits give up their old life and move to your village!")
            : L.T("The bandits laugh at you. They are coming today!"));
        session.ShowState();
    }
}
