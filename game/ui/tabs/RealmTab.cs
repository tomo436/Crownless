using System;
using System.Collections.Generic;
using System.Linq;
using Crownless.Simulation;
using Crownless.Simulation.Neighbors;
using Crownless.Simulation.Realms;
using Crownless.Simulation.Trade;
using Godot;

namespace Crownless;

/// <summary>Your place in the world: your realm, your lord, people on the road and all other villages.</summary>
public partial class RealmTab : PanelContainer
{
    private const int LinesPerPage = 7;

    private readonly Pages _villages = new(LinesPerPage, Icons.Get(Symbol.House));
    private readonly VBoxContainer _caravanButtons = new();
    private readonly Dictionary<int, Button> _caravans = [];
    private Label _summary = null!;
    private Button _realm = null!, _lord = null!, _war = null!, _settlers = null!;

    public event Action? RealmChosen;
    public event Action? LordChosen;

    /// <summary>A war between two foreign kingdoms.</summary>
    public event Action? WarChosen;

    /// <summary>Your settlers on the road.</summary>
    public event Action? SettlersChosen;
    public event Action<int>? CaravanChosen;
    public event Action<int>? VillageChosen;

    public override void _Ready()
    {
        VBoxContainer rows = Ui.AddRows(this);
        Ui.AddTitle(rows, L.T("Your realm"));
        _summary = Ui.AddLabel(rows);
        _summary.Text = L.T("You rule over your own village only.\nOther villages can become vassals or allies.");
        _realm = Ui.AddButton(rows, "");
        _realm.Pressed += () => RealmChosen?.Invoke();
        _lord = Ui.AddButton(rows, "");
        _lord.Pressed += () => LordChosen?.Invoke();
        _war = Ui.AddButton(rows, "");
        _war.Pressed += () => WarChosen?.Invoke();
        _settlers = Ui.AddButton(rows, "");
        _settlers.Pressed += () => SettlersChosen?.Invoke();
        rows.AddChild(_caravanButtons);
        Label heading = Ui.AddLabel(rows);
        heading.Text = L.T("Villages and their relationship with you");
        heading.CustomMinimumSize = new Vector2(Ui.TabWidth, 0);
        rows.AddChild(_villages);
        _villages.Chosen += id => VillageChosen?.Invoke(id);
    }

    public void ShowState(GameState game)
    {
        if (!Visible) return;
        _summary.Visible = game.Realm is null && game.Lord is null;
        _realm.Visible = game.Realm is not null;
        if (game.Realm is { } realm)
        {
            _realm.Text = L.F($"Realm of {realm.Name}, vassals: {game.Vassals.Count()}");
            _realm.AddThemeColorOverride("font_color", Ui.RealmColors[realm.Color].Lightened(0.35f));
        }
        _lord.Visible = game.Lord is not null;
        if (game.Lord is { } lord && game.FindKingdom(lord.KingdomId) is { } kingdom)
        {
            _lord.Text = L.F($"Vassal of {game.FindNeighbor(lord.KingdomId)!.Name}, tribute in {Texts.InDays(game.DaysUntilTribute)}");
            _lord.AddThemeColorOverride("font_color", Ui.KingdomColors[kingdom.Color].Lightened(0.35f));
        }
        _war.Visible = game.Wars.Count > 0;
        if (game.Wars.FirstOrDefault() is { } war) _war.Text = L.F($"War: {game.FindNeighbor(war.Attacker.KingdomId)!.Name} against {game.FindNeighbor(war.Defender.KingdomId)!.Name}");
        Settlers? settlers = game.Settlers.FirstOrDefault(s => s.AreYours);
        _settlers.Visible = settlers is not null;
        if (settlers is not null) _settlers.Text = L.F($"Your settlers, arrival in about {Texts.InDays(game.GetDaysLeft(settlers))}");
        ShowCaravans(game);
        _villages.ShowLines(game.Neighbors.OrderBy(n => n.IsAbandoned).ThenBy(game.GetTravelDays).Select(n =>
            new Pages.Line(n.Id, $"{n.Name}, {Texts.Days(game.GetTravelDays(n))}", Texts.DescribeTie(game, n), GetColor(game, n))));
        ResetSize();
    }

    private static Color GetColor(GameState game, Neighbor village) =>
        village.Vassalage is not null && game.Realm is { } realm ? Ui.RealmColors[realm.Color].Lightened(0.3f)
        : game.KingdomOf(village) is { } kingdom ? Ui.KingdomColors[kingdom.Color]
        : village.Alliance is not null ? Color.FromHtml("4fe3a5") : Colors.White;

    private void ShowCaravans(GameState game)
    {
        foreach (int id in _caravans.Keys.Except(game.Caravans.Select(c => c.Id)).ToList())
        {
            _caravanButtons.RemoveChild(_caravans[id]);
            _caravans[id].QueueFree();
            _caravans.Remove(id);
        }
        foreach (Caravan caravan in game.Caravans)
        {
            if (!_caravans.TryGetValue(caravan.Id, out Button? button))
            {
                button = Ui.AddButton(_caravanButtons, "");
                button.Pressed += () => CaravanChosen?.Invoke(caravan.Id);
                _caravans[caravan.Id] = button;
            }
            button.Text = L.F($"Caravan {game.FindNeighbor(caravan.Plan.NeighborId)?.Name}: {Texts.Describe(caravan)}");
            button.AddThemeColorOverride("font_color", caravan.IsUnderAttack ? Ui.DangerColor : Style.Text);
        }
    }
}
