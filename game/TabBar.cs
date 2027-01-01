using System;
using System.Collections.Generic;
using Crownless.Simulation;
using Crownless.Simulation.Victory;
using Godot;

namespace Crownless;

/// <summary>Windows that open above the tabs at the bottom.</summary>
public enum Tab
{
    Build,
    Village,
    Troops,
    Realm,
    Chronicle,
}

/// <summary>The tabs at the bottom left. At most one window is open at a time.</summary>
public partial class TabBar : PanelContainer
{
    private readonly Dictionary<Tab, Button> _buttons = [];
    private Button _goals = null!, _map = null!;

    public event Action<Tab>? TabChosen;
    public event Action? GoalsChosen;
    public event Action? MapChosen;

    public override void _Ready()
    {
        var row = new HBoxContainer();
        AddChild(row);
        AddTab(row, Tab.Build, L.T("Build", "tab"), Symbol.Build, "B");
        AddTab(row, Tab.Village, L.T("Village", "tab"), Symbol.House, "V");
        AddTab(row, Tab.Troops, L.T("Troops"), Symbol.Shield, "T");
        AddTab(row, Tab.Realm, L.T("Realm"), Symbol.Crown, "R");
        AddTab(row, Tab.Chronicle, L.T("Chronicle"), Symbol.Scroll, "C");
        _goals = AddButton(row, L.T("Goals"), Symbol.Goal, L.T("How to win the game, and how far you are (G)"));
        _goals.Pressed += () => GoalsChosen?.Invoke();
        _map = AddButton(row, L.T("Map"), Symbol.Map, L.T("Overview map") + " (K)");
        _map.Pressed += () => MapChosen?.Invoke();
        SetAnchorsAndOffsetsPreset(LayoutPreset.BottomLeft);
        GrowVertical = GrowDirection.Begin;
        OffsetLeft = Ui.Edge;
        OffsetBottom = -Ui.Edge;
    }

    public void ShowState(GameState game, Tab? open, bool isMapOpen)
    {
        foreach ((Tab tab, Button button) in _buttons) button.SetPressedNoSignal(tab == open);
        _map.SetPressedNoSignal(isMapOpen);
        int reached = game.Chronicle.Triumphs.Count;
        _goals.Text = reached == 0 ? L.T("Goals") : $"{L.T("Goals")} {reached}/{Enum.GetValues<VictoryGoal>().Length}";
        _goals.SetPressedNoSignal(false);
    }

    private void AddTab(Container row, Tab tab, string text, Symbol symbol, string key)
    {
        Button button = AddButton(row, text, symbol, $"{text} ({key})");
        button.Name = $"Tab_{tab}";
        button.Pressed += () => TabChosen?.Invoke(tab);
        _buttons[tab] = button;
    }

    private static Button AddButton(Container row, string text, Symbol symbol, string tooltip)
    {
        Button button = Ui.AddToggle(row, text);
        button.Icon = Icons.Get(symbol);
        button.TooltipText = tooltip;
        return button;
    }
}
