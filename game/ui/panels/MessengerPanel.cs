using System;
using System.Linq;
using Crownless.Simulation;
using Crownless.Simulation.Neighbors;
using Crownless.Simulation.People;
using Crownless.Simulation.Realms;
using Godot;

namespace Crownless;

/// <summary>Shows what a messenger wants: help for an ally, or an alliance. Takes your answer.</summary>
public partial class MessengerPanel : PanelContainer
{
    private Label _name = null!, _details = null!;
    private TextureRect _portrait = null!;
    private Button _accept = null!, _refuse = null!;

    /// <summary>True if you agree.</summary>
    public event Action<bool>? AnswerChosen;

    /// <summary>Show the village the messenger comes from.</summary>
    public event Action<int>? VillageChosen;

    private int _villageId;

    public override void _Ready()
    {
        VBoxContainer rows = Ui.AddRows(this);
        _name = Ui.AddTitle(rows, out _portrait);
        _details = Ui.AddLabel(rows);
        _accept = Ui.AddButton(rows, "");
        _accept.Pressed += () => AnswerChosen?.Invoke(true);
        _refuse = Ui.AddButton(rows, "");
        _refuse.Pressed += () => AnswerChosen?.Invoke(false);
        _refuse.AddThemeColorOverride("font_color", Ui.DangerColor);
        Ui.AddButton(rows, L.T("Show village")).Pressed += () => VillageChosen?.Invoke(_villageId);
        Visible = false;
    }

    public void ShowMessenger(GameState game, Messenger? messenger)
    {
        Visible = messenger is not null;
        if (messenger is null) return;

        _villageId = messenger.VillageId;
        Neighbor village = game.FindNeighbor(_villageId)!;
        _name.Text = L.F($"Messenger from {village.Name}");
        Ui.ShowRuler(_portrait, messenger is { IsWaiting: true, IsOffer: true } ? game.FindKingdom(village.Id)?.Ruler : null);
        _accept.Visible = _refuse.Visible = messenger.IsWaiting;
        _details.Text = messenger.IsLeaving ? L.T("The messenger is heading home.") : !messenger.IsWaiting ? L.T("The messenger is on the way to your campfire.")
            : (messenger.IsOffer ? DescribeOffer(game, village) : DescribePlea(game, village))
                + L.F($"\n\nThe messenger waits another {Texts.Days(game.Date.DaysUntil(messenger.LeavesTick))}.\nNo answer counts as a refusal.");
        _accept.Text = messenger.IsOffer ? L.T("Accept the alliance") : L.T("Promise help");
        _accept.TooltipText = messenger.IsOffer ? L.T("From now on you help each other in danger.") : L.T("You then have to send a squad there in time.\nWhoever breaks a promise loses their good name.");
        _refuse.Text = messenger.IsOffer ? L.T("Decline", "alliance") : L.T("Refuse help");
        _refuse.TooltipText = messenger.IsOffer ? L.T("The relationship suffers a little.") : L.T("The alliance and your reputation suffer,\nbut less than from a broken promise.");
        ResetSize();
    }

    private static string DescribeOffer(GameState game, Neighbor village)
    {
        string from = game.FindKingdom(village.Id) is { } kingdom ? L.F($"{Texts.Title(kingdom.Ruler)} of {village.Name}") : village.Name;
        return L.F($"{from} offers you an alliance.\n\nAllies send you fighters when bandits\nor an army threaten your village.\nThey expect the same from you.\nFighters there: about {village.Fighters}.");
    }

    private static string DescribePlea(GameState game, Neighbor village)
    {
        if (game.Plea is not { } plea) return "";
        int days = game.GetDaysLeft(plea), healthy = game.Residents.Count(r => r is { IsWounded: false, CampaignId: 0, CaravanId: 0, IsLevy: false });
        string danger = plea.KingdomId == 0 ? L.F($"Bandits want to raid {village.Name}.") : L.F($"An army from {game.FindNeighbor(plea.KingdomId)!.Name} is marching against {village.Name}.");
        return L.F($"{danger}\nYour ally asks you for help.\n\nAttack in about: {Texts.Days(days)}\nEnemies: about {Texts.People(plea.Strength)}\nDefenders there: about {village.Fighters}\nWay there: {Texts.Days(game.GetTravelDays(village))}\nHealthy in your village: {Texts.People(healthy)}");
    }
}
