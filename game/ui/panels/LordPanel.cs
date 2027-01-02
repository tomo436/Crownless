using System;
using Crownless.Simulation;
using Crownless.Simulation.Realms;
using Godot;

namespace Crownless;

/// <summary>Your lord: what is demanded, what you get for it and how to become free again.</summary>
public partial class LordPanel : PanelContainer
{
    private enum Question
    {
        None,
        Ransom,
        Revolt,
    }

    private Label _name = null!, _details = null!, _hint = null!;
    private TextureRect _portrait = null!;
    private Button _ransom = null!, _revolt = null!;
    private Question _asked;

    public event Action? RansomChosen;
    public event Action? RevoltChosen;
    public event Action? JumpChosen;
    public event Action? QuestionAsked;

    public override void _Ready()
    {
        VBoxContainer rows = Ui.AddRows(this);
        _name = Ui.AddTitle(rows, out _portrait);
        _details = Ui.AddLabel(rows);
        Ui.AddButton(rows, L.T("Go to capital")).Pressed += () => JumpChosen?.Invoke();
        _ransom = Ui.AddButton(rows, "");
        _ransom.TooltipText = L.T("Then you are free, and your lord leaves you alone for a year.");
        _ransom.Pressed += () => AskOrDo(Question.Ransom, RansomChosen);
        _revolt = Ui.AddButton(rows, "");
        _revolt.AddThemeColorOverride("font_color", Ui.DangerColor);
        _revolt.TooltipText = L.T("You stop paying, and your lord sends an army.\nIf you repel it, you stay free.\nIf you lose, it plunders and high tribute is demanded afterwards.");
        _revolt.Pressed += () => AskOrDo(Question.Revolt, RevoltChosen);
        _hint = Ui.AddLabel(rows);
        Visible = false;
    }

    public void ShowLord(GameState game, bool isSelected)
    {
        Visible = isSelected && game.Lord is not null;
        if (!Visible || game.Lord is not { } lord)
        {
            _asked = Question.None;
            return;
        }

        string name = game.FindNeighbor(lord.KingdomId)!.Name;
        _name.Text = L.F($"Your lord: {name}");
        var tribute = game.GetOwnTribute();
        int army = game.GetPunishmentSize();
        Kingdom kingdom = game.FindKingdom(lord.KingdomId)!;
        Ui.ShowRuler(_portrait, kingdom.Ruler);
        _details.Text = Texts.Describe(kingdom.Ruler, game.Date, kingdom.IsGreedy) + "\n" + L.F($"Your village is a vassal but still leads itself.\nTribute: {Texts.Name(lord.Tribute)}, paid at the start of\nspring, summer and autumn\n\n")
            + L.F($"Next payment in {Texts.InDays(game.DaysUntilTribute)}, as of today:\n{(tribute.Count == 0 ? L.T("nothing") : Texts.List(tribute))}\n\n")
            + L.T("In return fewer bandits come, and before a raid\nyour lord sends helpers. No kingdom threatens you.\n\n")
            + (army == 0 ? L.T("Your lord has no fighters for an army right now.") : L.F($"A revolt would bring {Texts.People(army)} against you."));
        FreedomProblem ransom = game.CheckFreedomRansom(), revolt = game.CheckRevolt();
        _ransom.Disabled = ransom != FreedomProblem.None;
        _revolt.Disabled = revolt != FreedomProblem.None;
        _ransom.Text = _asked == Question.Ransom ? L.F($"Yes, pay {game.FreedomPrice} gold!") : L.F($"Buy freedom for {game.FreedomPrice} gold");
        _revolt.Text = _asked == Question.Revolt ? L.T("Yes, we fight!") : L.T("Start a revolt");
        _hint.Text = Texts.Describe(ransom);
        _hint.Visible = _hint.Text.Length > 0;
        ResetSize();
    }

    /// <summary>Neither can be undone, so the button asks first.</summary>
    private void AskOrDo(Question question, Action? action)
    {
        if (_asked == question)
        {
            _asked = Question.None;
            action?.Invoke();
            return;
        }
        _asked = question;
        QuestionAsked?.Invoke();
    }
}
