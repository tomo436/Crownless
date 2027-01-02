using System.Linq;
using Crownless.Simulation;
using Crownless.Simulation.Recruiting;
using Godot;

namespace Crownless;

/// <summary>Everything the leader does in person: walking, fighting, talking to strangers, visiting, and arranging the succession.</summary>
public sealed class LeaderControl : IControl
{
    private readonly Session _session;
    private readonly Navigator _navigator;
    private bool _isTalkOpen;
    private bool _isPausedForTalk;

    public LeaderControl(Session session, Navigator navigator)
    {
        _session = session;
        _navigator = navigator;
        session.Started += () => _isTalkOpen = _isPausedForTalk = false;
    }

    private GameState Game => _session.Game;
    private Hud Hud => _session.Hud;

    public void Connect(Hud hud)
    {
        hud.StrangerPanel.TalkChosen += () => TalkTo(_session.Selection.PersonId);
        hud.TalkPanel.AskChosen += AskForWish;
        hud.TalkPanel.MealChosen += ShareMeal;
        hud.TalkPanel.OfferChosen += MakeOffer;
        hud.TalkPanel.EndChosen += EndTalk;
        hud.EnemyPanel.AttackChosen += () => Attack(_session.Selection.EnemyId);
        hud.NeighborPanel.VisitChosen += Visit;
        hud.ResidentPanel.SuccessorChosen += NameSuccessor;
        hud.ResidentPanel.MarriageChosen += Marry;
    }

    /// <summary>Sends the leader to a place, or to whoever is there.</summary>
    public void Send(Vector2 worldPosition)
    {
        int? person = _session.World.FindPersonAt(worldPosition);
        int? enemy = _session.World.FindEnemyAt(worldPosition);
        if (Game.Strangers.Any(s => s.Id == person)) TalkTo(person);
        else if (Game.Merchant is { } merchant && merchant.Id == person) _navigator.ShowPerson(merchant.Id);
        else if (Game.Envoy is { } envoy && envoy.Id == person) _navigator.ShowPerson(envoy.Id);
        else if (Game.Messenger is { } messenger && messenger.Id == person) _navigator.ShowPerson(messenger.Id);
        else if (enemy is not null) Attack(enemy);
        else if (_navigator.IsCampAt(worldPosition)) _session.ShowOrder(Game.AttackCamp());
        else _session.ShowOrder(Game.SendLeader(WorldView.ToTile(worldPosition)));
    }

    /// <summary>To be called all the time: opens and closes the conversation. Time stands still while it is going on.</summary>
    public void UpdateTalk()
    {
        if (Game.IsTalking == _isTalkOpen || _session.IsTitle) return;
        _isTalkOpen = Game.IsTalking;
        if (_isTalkOpen)
        {
            _session.Cancel();
            Greet();
            _session.JumpTo(Game.Leader!.Tile);
            _isPausedForTalk = !_session.IsPaused;
            _session.Pause();
        }
        else if (_isPausedForTalk) _session.Resume();
        _session.ShowState();
    }

    /// <summary>The stranger says their greeting, if there is a conversation.</summary>
    public void Greet()
    {
        if (Game.IsTalking) Hud.TalkPanel.Say(Texts.Greeting(Game.TalkPartner!.Kind));
    }

    private void TalkTo(int? strangerId)
    {
        if (Game.Strangers.FirstOrDefault(s => s.Id == strangerId) is { } stranger) _session.ShowOrder(Game.TalkTo(stranger));
    }

    private void AskForWish()
    {
        Game.AskForWish();
        Hud.TalkPanel.Say(Texts.Answer(Game.TalkPartner!.Wish));
        _session.ShowState();
    }

    private void ShareMeal()
    {
        if (Game.TryShareMeal()) Hud.TalkPanel.Say(L.T("Thank you. Nobody has been this kind to me in a long time."));
        _session.ShowState();
    }

    private void MakeOffer(Offer offer)
    {
        string name = Game.TalkPartner!.Person.Name;
        switch (Game.MakeOffer(offer))
        {
            case OfferResult.Accepted: Hud.ShowNews(L.F($"{name} moves to your village!")); break;
            case OfferResult.Declined: Hud.TalkPanel.Say(L.T("That does not convince me yet.")); break;
            case OfferResult.Left: Hud.ShowNews(L.F($"{name} refuses and moves on.")); break;
        }
        _session.ShowState();
    }

    private void EndTalk()
    {
        Game.EndTalk();
        _session.ShowState();
    }

    private void Attack(int? enemyId)
    {
        if (Game.Enemies.FirstOrDefault(e => e.Id == enemyId) is { } enemy) _session.ShowOrder(Game.Attack(enemy));
    }

    private void Visit()
    {
        if (Game.FindNeighbor(_session.Selection.NeighborId ?? 0) is { } neighbor) _session.ShowOrder(Game.Visit(neighbor));
    }

    private void NameSuccessor()
    {
        if (Game.Residents.FirstOrDefault(r => r.Id == _session.Selection.PersonId) is { IsLeader: false } resident) Game.NameSuccessor(resident);
        _session.ShowState();
    }

    private void Marry()
    {
        if (Game.Residents.FirstOrDefault(r => r.Id == _session.Selection.PersonId) is { } resident) Game.TryMarry(resident);
        _session.ShowState();
    }
}
