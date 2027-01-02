using System;
using System.Collections.Generic;
using System.Linq;
using Crownless.Simulation;
using Crownless.Simulation.People;
using Crownless.Simulation.Realms;
using Godot;

namespace Crownless;

/// <summary>Shows what the envoy of a foreign kingdom demands and takes your answer.</summary>
public partial class EnvoyPanel : PanelContainer
{
    private Label _name = null!, _details = null!;
    private TextureRect _portrait = null!;
    private readonly Dictionary<EnvoyAnswer, Button> _answers = [];

    private bool _isAsked;

    public event Action<EnvoyAnswer>? AnswerChosen;
    public event Action? QuestionAsked;

    public override void _Ready()
    {
        VBoxContainer rows = Ui.AddRows(this);
        _name = Ui.AddTitle(rows, out _portrait);
        _details = Ui.AddLabel(rows);
        AddAnswer(rows, EnvoyAnswer.Pay, L.T("Meet the demand"), L.T("They then leave you alone for a year. Your reputation suffers,\nand next time they demand more."));
        AddAnswer(rows, EnvoyAnswer.Gift, L.T("Buy time with the gift"), L.T("Gives you a few days to prepare.\nThe next gift has to be bigger."));
        AddAnswer(rows, EnvoyAnswer.Refuse, L.T("Refuse"), L.T("They send an army against your village.\nRaise the alarm in time and position your squads.\nIf you lose, they plunder, and your village becomes their vassal."));
        AddAnswer(rows, EnvoyAnswer.Submit, "", L.T("You pay only low tribute and are protected from bandits.\nYou keep leading your village. Your reputation suffers, and your own\nvassals lose trust. Later you can become free again\nwith gold or a revolt."));
        _answers[EnvoyAnswer.Refuse].AddThemeColorOverride("font_color", Ui.DangerColor);
        Visible = false;
    }

    public void ShowEnvoy(GameState game, Envoy? envoy)
    {
        Visible = envoy is not null;
        if (envoy is not { IsWaiting: true }) _isAsked = false;
        if (envoy is null) return;

        string kingdom = game.FindNeighbor(envoy.KingdomId)!.Name;
        _name.Text = L.F($"Envoy from {kingdom}");
        Ui.ShowRuler(_portrait, envoy.IsWaiting ? game.FindKingdom(envoy.KingdomId)!.Ruler : null);
        Resident[] healthy = game.Residents.Where(r => r is { IsWounded: false, CampaignId: 0, CaravanId: 0 }).ToArray();
        _details.Text = envoy.IsLeaving ? L.T("The envoy is heading home.") : !envoy.IsWaiting ? L.T("The envoy is on the way to your campfire.")
            : L.F($"{Texts.Title(game.FindKingdom(envoy.KingdomId)!.Ruler)} of {kingdom} demands:\n{Texts.List(envoy.Demand)}\n\nA gift would also do for now:\n{Texts.List(envoy.Gift)}\n\n")
                + L.F($"If you refuse, they send {Texts.People(envoy.ArmySize)}.\nHealthy in the village: {Texts.People(healthy.Length)}, of them soldiers: {healthy.Count(r => r.IsTrainedSoldier)}.\n\n")
                + L.F($"The envoy waits another {Texts.Days(game.Date.DaysUntil(envoy.LeavesTick))}.\nNo answer counts as a refusal.");
        foreach ((EnvoyAnswer answer, Button button) in _answers)
        {
            button.Visible = envoy.IsWaiting;
            button.Disabled = !game.CanAnswer(answer);
        }
        _answers[EnvoyAnswer.Submit].Text = _isAsked ? L.T("Yes, become a vassal!") : L.T("Submit");
        ResetSize();
    }

    private void AddAnswer(Container rows, EnvoyAnswer answer, string text, string tooltip)
    {
        Button button = Ui.AddButton(rows, text);
        button.TooltipText = tooltip;
        button.Pressed += () =>
        {
            // Nobody should give up their freedom by accident.
            bool isQuestion = answer == EnvoyAnswer.Submit && !_isAsked;
            _isAsked = isQuestion;
            if (isQuestion) QuestionAsked?.Invoke();
            else AnswerChosen?.Invoke(answer);
        };
        _answers[answer] = button;
    }
}
