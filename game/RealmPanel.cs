using System;
using System.Collections.Generic;
using System.Linq;
using Crownless.Simulation;
using Crownless.Simulation.Neighbors;
using Crownless.Simulation.Realms;
using Godot;

namespace Crownless;

/// <summary>Your realm: name and colour, all vassals and the tribute of the selected vassal.</summary>
public partial class RealmPanel : PanelContainer
{
    private readonly LineEdit _name = new();
    private readonly List<Button> _colors = [];
    private readonly GridContainer _vassalButtons = new() { Columns = 2 };
    private readonly Dictionary<int, Button> _vassals = [];
    private readonly Dictionary<TributeLevel, Button> _gold = [], _goods = [], _troops = [];
    private Label _summary = null!, _details = null!, _unrest = null!, _next = null!;
    private Control _tribute = null!, _orders = null!;
    private Button _release = null!;
    private int _color;
    private int? _shownId, _askedId;
    private bool _isOpen;
    private GameState? _game;

    public event Action<string, int>? RenameChosen;
    public event Action<int>? VassalChosen;
    public event Action<TributeLevel, TributeLevel, TributeLevel>? TributeChosen;
    public event Action? StationChosen;
    public event Action? JumpChosen;
    public event Action? ReleaseChosen;
    public event Action? QuestionAsked;

    public override void _Ready()
    {
        VBoxContainer rows = Ui.AddRows(this);
        _name.MaxLength = Realm.MaxNameLength;
        _name.AddThemeFontSizeOverride("font_size", 20);
        _name.TooltipText = L.T("Name of your capital and your realm. Click into it to change it and confirm with Enter.");
        _name.TextSubmitted += _ => _name.ReleaseFocus();
        _name.FocusExited += () =>
        {
            if (_isOpen) RenameChosen?.Invoke(_name.Text, _color);
        };
        rows.AddChild(_name);
        var colors = new HBoxContainer();
        rows.AddChild(colors);
        for (int i = 0; i < Realm.Colors; i++) AddColor(colors, i);
        _summary = Ui.AddLabel(rows);
        rows.AddChild(_vassalButtons);

        _details = Ui.AddLabel(rows);
        _unrest = Ui.AddLabel(rows);
        _unrest.AddThemeColorOverride("font_color", Ui.DangerColor);
        var table = new GridContainer { Columns = 5 };
        rows.AddChild(table);
        _tribute = table;
        AddLevels(table, L.T("Gold"), _gold);
        AddLevels(table, L.T("Goods", "tribute"), _goods);
        AddLevels(table, L.T("Troops"), _troops);
        _troops[TributeLevel.None].Text = L.T("None", "feminine");
        foreach (Button button in _troops.Values) button.TooltipText = L.T("The village sends people who eat with you and follow your orders until winter. It resents losses.");
        _next = Ui.AddLabel(rows);
        var orders = new HBoxContainer();
        rows.AddChild(orders);
        _orders = orders;
        Ui.AddButton(orders, L.T("Go to village")).Pressed += () => JumpChosen?.Invoke();
        Button station = Ui.AddButton(orders, L.T("Station"));
        station.TooltipText = L.T("Sends squads to protect this village. They fight bandits, make revolts less likely and put them down.");
        station.Pressed += () => StationChosen?.Invoke();
        _release = Ui.AddButton(orders, "");
        _release.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _release.TooltipText = L.T("The village is free again and pays no more tribute. Your reputation and the relationship improve a little.");
        _release.Pressed += AskOrRelease;
        Visible = false;
    }

    /// <param name="vassalId">The selected vassal, 0 for the first one, or null if the panel is closed.</param>
    public void ShowState(GameState game, int? vassalId)
    {
        // Anyone clicking beside the panel instead of pressing Enter keeps the typed name anyway.
        bool wasTyping = _name.HasFocus() && _game == game;
        _game = game;
        _isOpen = vassalId is not null && game.Realm is not null;
        Visible = _isOpen;
        if (!_isOpen || game.Realm is not { } realm)
        {
            _askedId = null;
            if (wasTyping) RenameChosen?.Invoke(_name.Text, _color);
            return;
        }

        _color = realm.Color;
        if (!_name.HasFocus() && _name.Text != realm.Name) _name.Text = realm.Name;
        for (int i = 0; i < _colors.Count; i++) _colors[i].SetPressedNoSignal(i == realm.Color);
        List<Neighbor> vassals = game.Vassals.ToList();
        _summary.Text = L.F($"Capital of your realm\n{(vassals.Count == 0 ? L.T("You have no vassals right now.") : L.F($"Vassals: {vassals.Count}"))}");
        Neighbor? shown = vassals.Find(v => v.Id == vassalId) ?? vassals.FirstOrDefault();
        ShowList(vassals, shown);
        if (_askedId != shown?.Id) _askedId = null;
        _shownId = shown?.Id;
        _details.Visible = _unrest.Visible = _tribute.Visible = _next.Visible = _orders.Visible = shown is not null;
        if (shown?.Vassalage is { } bond) ShowVassal(game, shown, bond);
        ResetSize();
    }

    private void ShowList(List<Neighbor> vassals, Neighbor? shown)
    {
        foreach (int id in _vassals.Keys.Except(vassals.Select(v => v.Id)).ToList())
        {
            _vassalButtons.RemoveChild(_vassals[id]);
            _vassals[id].QueueFree();
            _vassals.Remove(id);
        }
        foreach (Neighbor vassal in vassals)
        {
            if (!_vassals.TryGetValue(vassal.Id, out Button? button))
            {
                button = Ui.AddToggle(_vassalButtons, "");
                button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                int id = vassal.Id;
                button.Pressed += () => VassalChosen?.Invoke(id);
                _vassals[id] = button;
            }
            button.SetPressedNoSignal(vassal == shown);
            button.Text = L.F($"{vassal.Name}: loyalty {vassal.Vassalage!.Loyalty:F0}");
        }
    }

    private void ShowVassal(GameState game, Neighbor vassal, Vassalage bond)
    {
        float change = game.GetLoyaltyPerYear(vassal);
        _details.Text = L.F($"\n{vassal.Name}: {vassal.Residents} residents, mood {Texts.DescribeMood(vassal.Mood)}\n")
            + L.F($"Loyalty: {bond.Loyalty:F0} of 100, {(change == 0 ? L.T("stays the same") : L.F($"about {change:+0;-0} per year"))}")
            + (vassal.IsHungry ? L.T("\nThere is famine there, which costs loyalty.") : "")
            + (game.GetGuards(vassal).Count() is > 0 and int guards ? L.F($"\nStationed: {Texts.People(guards)}") : "");
        _unrest.Visible = bond.Unrest != Unrest.None;
        _unrest.Text = vassal.Battle is not null ? L.T("A revolt is raging here!")
            : bond.Unrest == Unrest.Rebellious ? L.F($"Pays nothing. Risk of a revolt: {game.GetRevoltChance(vassal)}% per day")
            : L.F($"Pays nothing while loyalty is below {Vassalage.RefusesBelow:F0}.");
        foreach ((TributeLevel level, Button button) in _gold) button.SetPressedNoSignal(level == bond.Gold);
        foreach ((TributeLevel level, Button button) in _goods) button.SetPressedNoSignal(level == bond.Goods);
        foreach ((TributeLevel level, Button button) in _troops) button.SetPressedNoSignal(level == bond.Troops);
        _next.Text = L.F($"Next payment in {Texts.InDays(game.DaysUntilTribute)}, as of today:\n{DescribeNext(game, vassal, bond)}");
        _release.Disabled = vassal.Battle is not null;
        _release.Text = _askedId is null ? L.T("Release into freedom") : L.T("Yes, release!");
    }

    private static string DescribeNext(GameState game, Neighbor vassal, Vassalage bond)
    {
        if (bond.Unrest != Unrest.None) return L.T("nothing");
        var tribute = game.GetTribute(vassal);
        int levies = game.GetLevySize(vassal);
        string text = tribute.Count == 0 ? "" : Texts.List(tribute);
        if (levies > 0) text += L.F($"{(text.Length > 0 ? "\n" : "")}{Texts.People(levies)} until winter");
        return text.Length > 0 ? text : L.T("nothing");
    }

    private void AskOrRelease()
    {
        if (_askedId is null)
        {
            _askedId = _shownId;
            QuestionAsked?.Invoke();
            return;
        }
        _askedId = null;
        ReleaseChosen?.Invoke();
    }

    private void AddLevels(Container table, string title, Dictionary<TributeLevel, Button> buttons)
    {
        Ui.AddLabel(table).Text = title;
        foreach (TributeLevel level in Enum.GetValues<TributeLevel>())
        {
            Button button = Ui.AddToggle(table, Texts.Name(level));
            button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            button.TooltipText = L.T("High tribute lowers loyalty and harms the village in the long run. It is paid at the start of spring, summer and autumn.");
            button.Pressed += () =>
            {
                TributeLevel Pick(Dictionary<TributeLevel, Button> row) => buttons == row ? level : PressedLevel(row);
                TributeChosen?.Invoke(Pick(_gold), Pick(_goods), Pick(_troops));
            };
            buttons[level] = button;
        }
    }

    private static TributeLevel PressedLevel(Dictionary<TributeLevel, Button> buttons) => buttons.First(b => b.Value.ButtonPressed).Key;

    private void AddColor(Container parent, int index)
    {
        Button button = Ui.AddToggle(parent, "");
        button.CustomMinimumSize = new Vector2(36, 24);
        button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        button.TooltipText = L.T("Colour of your realm");
        foreach (string state in new[] { "normal", "hover", "pressed", "hover_pressed" })
        {
            var style = new StyleBoxFlat { BgColor = Ui.RealmColors[index], BorderColor = Colors.White };
            if (state.EndsWith("pressed")) style.SetBorderWidthAll(3);
            button.AddThemeStyleboxOverride(state, style);
        }
        button.Pressed += () => RenameChosen?.Invoke(_name.Text, index);
        _colors.Add(button);
    }
}
