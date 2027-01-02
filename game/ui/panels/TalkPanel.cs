using System;
using Crownless.Simulation;
using Crownless.Simulation.Recruiting;
using Godot;

namespace Crownless;

/// <summary>The conversation between leader and stranger.</summary>
public partial class TalkPanel : PanelContainer
{
    private const float TextWidth = 460;

    private Label _title = null!, _speech = null!, _note = null!;
    private Button _ask = null!, _meal = null!, _wishOffer = null!, _invite = null!;

    public event Action? AskChosen;
    public event Action? MealChosen;
    public event Action<Offer>? OfferChosen;
    public event Action? EndChosen;

    public override void _Ready()
    {
        VBoxContainer rows = Ui.AddRows(this);
        _title = Ui.AddTitle(rows);
        _speech = AddWrappedLabel(rows);
        _ask = AddChoice(rows, L.T("What do you need?"), () => AskChosen?.Invoke());
        _meal = AddChoice(rows, "", () => MealChosen?.Invoke());
        _wishOffer = AddChoice(rows, "", () => OfferChosen?.Invoke(Offer.Wish));
        _invite = AddChoice(rows, "", () => OfferChosen?.Invoke(Offer.Invitation));
        AddChoice(rows, L.T("Farewell."), () => EndChosen?.Invoke());
        _note = AddWrappedLabel(rows);
        _note.AddThemeColorOverride("font_color", Color.FromHtml("d8c49a"));
        Visible = false;
    }

    public void Say(string text) => _speech.Text = L.F($"“{text}”");

    public void ShowTalk(GameState game)
    {
        Visible = game.IsTalking;
        if (!Visible || game.TalkPartner is not { } stranger) return;

        bool isMet = game.IsWishMet(stranger);
        _title.Text = $"{stranger.Person.Name}, {Texts.Name(stranger.Kind, stranger.Person.IsFemale)}";
        _ask.Visible = !stranger.IsWishKnown;
        _meal.Text = L.F($"Share a meal with me. ({game.Stock.Food} left in storage)");
        _meal.Visible = !stranger.HasEaten;
        _meal.Disabled = game.Stock.Food == 0;
        _wishOffer.Visible = stranger.IsWishKnown;
        _wishOffer.Text = L.F($"{Texts.OfferText(stranger.Wish, isMet)} ({game.GetChance(stranger, Offer.Wish)}%)");
        _invite.Text = L.F($"Just come with me to my village. ({game.GetChance(stranger, Offer.Invitation)}%)");
        _note.Visible = stranger.IsWishKnown && !isMet;
        _note.Text = L.F($"A promise holds until the onset of winter, but at least 10 days. Required: {Texts.Requirement(game, stranger.Wish, game.Villagers + 1)}.");
        ResetSize();
    }

    private static Label AddWrappedLabel(Container parent)
    {
        Label label = Ui.AddLabel(parent);
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        label.CustomMinimumSize = new Vector2(TextWidth, 0);
        return label;
    }

    private static Button AddChoice(Container parent, string text, Action chosen)
    {
        Button button = Ui.AddButton(parent, text);
        button.Alignment = HorizontalAlignment.Left;
        button.Pressed += chosen;
        return button;
    }
}
