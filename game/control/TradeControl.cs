using Crownless.Simulation.Trade;

namespace Crownless;

/// <summary>Trades with merchants and sends caravans.</summary>
public sealed class TradeControl(Session session) : IControl
{
    public void Connect(Hud hud)
    {
        hud.TradePanel.BuyChosen += resource => ShowTrade(session.Game.TryBuy(resource));
        hud.TradePanel.SellChosen += resource => ShowTrade(session.Game.TrySell(resource));
        hud.NeighborPanel.CaravanChosen += () => EquipCaravan(NeighborPanel.FindFreePost(session.Game)?.Id, session.Selection.NeighborId);
        hud.StructurePanel.EquipChosen += () => EquipCaravan(session.Selection.StructureId, null);
        hud.StructurePanel.CancelCaravanChosen += CancelCaravan;
        hud.CaravanPanel.SendChosen += SendCaravan;
        hud.CaravanPanel.CloseChosen += session.Cancel;
    }

    private void ShowTrade(bool isDone)
    {
        if (!isDone) session.Hud.ShowMessage(L.T("This exchange is not possible right now."));
        session.ShowState();
    }

    /// <param name="neighborId">Destination that is already certain, otherwise the last one stays.</param>
    private void EquipCaravan(int? postId, int? neighborId)
    {
        if (postId is null) return;
        session.Cancel();
        if (neighborId is { } id) session.Hud.CaravanPanel.SetTarget(id);
        session.Selection.CaravanPostId = postId;
        session.ShowState();
    }

    private void SendCaravan(CaravanPlan plan)
    {
        if (session.Selection.CaravanPostId is not { } id || session.Game.Map.FindStructure(id) is not { } post) return;
        CaravanProblem problem = session.Game.SendCaravan(post, plan);
        session.Hud.ShowMessage(problem == CaravanProblem.None ? L.T("The carriers are gathering at the trading post.") : Texts.Describe(problem));
        if (problem == CaravanProblem.None) session.Cancel();
        else session.ShowState();
    }

    private void CancelCaravan()
    {
        if (session.Selection.StructureId is { } id && session.Game.FindCaravan(id) is { } caravan) session.Game.TryCancel(caravan);
        session.ShowState();
    }
}
