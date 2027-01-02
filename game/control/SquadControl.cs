using System;
using System.Linq;
using Crownless.Simulation;
using Crownless.Simulation.Combat;
using Crownless.Simulation.People;
using Godot;

namespace Crownless;

/// <summary>Commands squads, calls the militia and recruits soldiers.</summary>
public sealed class SquadControl(Session session, Navigator navigator) : IControl
{
    private GameState Game => session.Game;

    public Squad? SelectedSquad => Game.Squads.FirstOrDefault(s => s.Id == session.Selection.SquadId);

    public void Connect(Hud hud)
    {
        hud.AlarmChosen += ToggleAlarm;
        hud.SquadPanel.HoldChosen += () => Order(squad => Game.Hold(squad));
        hud.SquadPanel.RetreatChosen += () => Order(squad =>
        {
            Game.Retreat(squad);
            return OrderResult.Ok;
        });
        hud.SquadPanel.DismissChosen += Dismiss;
        hud.SquadPanel.QuestionAsked += session.ShowState;
        hud.StructurePanel.RecruitChosen += Recruit;
        hud.StructurePanel.DischargeChosen += Discharge;
        hud.StructurePanel.PayToggled += TogglePay;
    }

    /// <summary>Sends the selected squad to a place or against whoever is there.</summary>
    public void Send(Vector2 worldPosition)
    {
        int? enemyId = session.World.FindEnemyAt(worldPosition);
        Order(squad => Game.Enemies.FirstOrDefault(e => e.Id == enemyId) is { } enemy ? Game.Attack(squad, enemy)
            : navigator.IsCampAt(worldPosition) ? Game.AttackCamp(squad)
            : Game.Send(squad, WorldView.ToTile(worldPosition)));
    }

    /// <summary>Calls up the militia or sends everyone back to work.</summary>
    public void ToggleAlarm()
    {
        if (Game.IsLost || Game.IsTalking) return;
        session.Cancel();
        if (Game.Squads.Any(IsMilitiaAtHome))
        {
            foreach (Squad squad in Game.Squads.Where(IsMilitiaAtHome).ToList()) Game.Dismiss(squad);
            session.Hud.ShowMessage(L.T("All-clear! Everyone returns to work."));
            if (session.Hud.OpenTab == Tab.Troops) session.Hud.ToggleTab(Tab.Troops);
        }
        else
        {
            int called = Game.CallMilitia();
            session.Hud.ShowMessage(called > 0 ? L.F($"Alarm! {called} residents hurry to the fire.") : L.T("Nobody else can fight."));
            // The first squad is selected right away so that it can be sent immediately.
            session.Selection.SquadId = Game.Squads.FirstOrDefault(IsMilitiaAtHome)?.Id;
            if (session.Hud.OpenTab != Tab.Troops) session.Hud.ToggleTab(Tab.Troops);
        }
        session.ShowState();
    }

    private static bool IsMilitiaAtHome(Squad squad) => squad is { IsStanding: false, IsAway: false };

    private void Order(Func<Squad, OrderResult> order)
    {
        if (SelectedSquad is { } squad) session.ShowOrder(order(squad));
    }

    private void Dismiss()
    {
        if (SelectedSquad is { IsProfessional: false } squad) Game.Dismiss(squad);
        session.Cancel();
    }

    private void Recruit(SoldierKind kind)
    {
        if (session.Selection.StructureId is { } id && Game.Map.FindStructure(id) is { } barracks && Game.Recruit(barracks, kind) is var problem and not RecruitProblem.None)
        {
            session.Hud.ShowMessage(Texts.Describe(problem, kind));
        }
        session.ShowState();
    }

    private void Discharge(int id)
    {
        if (Game.Residents.FirstOrDefault(r => r.Id == id) is { } soldier) Game.Discharge(soldier);
        session.ShowState();
    }

    private void TogglePay()
    {
        Game.PaysSoldiers = !Game.PaysSoldiers;
        session.ShowState();
    }
}
