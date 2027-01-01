using System;
using System.Collections.Generic;
using System.Linq;
using Crownless.Simulation;
using Crownless.Simulation.World;
using Godot;
using Resource = Crownless.Simulation.Economy.Resource;

namespace Crownless;

/// <summary>The build menu: all buildings the player can place, sorted by what they are good for.</summary>
public partial class BuildPanel : PanelContainer
{
    private static readonly Vector2 CardSize = new(112, 122);

    private readonly Dictionary<StructureKind, Button> _buttons = [];
    private readonly List<(Button Tab, Container Cards)> _groups = [];

    public event Action<StructureKind>? KindChosen;

    private static (string Name, StructureKind[] Kinds)[] Groups =>
    [
        (L.T("Homes"), [StructureKind.Hut, StructureKind.Townhouse, StructureKind.Storage, StructureKind.Well, StructureKind.Healer, StructureKind.Chapel]),
        (L.T("Food"), [StructureKind.Farmhouse, StructureKind.Bakery, StructureKind.HunterLodge, StructureKind.Pasture]),
        (L.T("Crafts"), [StructureKind.Woodcutter, StructureKind.CharcoalKiln, StructureKind.Workshop, StructureKind.Quarry, StructureKind.Mine, StructureKind.Smithy, StructureKind.Weaver]),
        (L.T("Trade and defence"), [StructureKind.TradingPost, StructureKind.Barracks, StructureKind.Watchtower, StructureKind.Wall]),
    ];

    public override void _Ready()
    {
        VBoxContainer rows = Ui.AddRows(this);
        var tabs = new HBoxContainer();
        rows.AddChild(tabs);
        var group = new ButtonGroup();
        foreach ((string name, StructureKind[] kinds) in Groups)
        {
            var cards = new HBoxContainer { Visible = _groups.Count == 0 };
            rows.AddChild(cards);
            int index = _groups.Count;
            Button tab = Ui.AddToggle(tabs, name, group);
            tab.SetPressedNoSignal(index == 0);
            tab.Pressed += () => ShowGroup(index);
            _groups.Add((tab, cards));
            foreach (StructureKind kind in kinds) AddCard(cards, kind);
        }
    }

    public void ShowState(GameState game, StructureKind? placing)
    {
        foreach ((StructureKind kind, Button button) in _buttons)
        {
            StructureInfo info = StructureInfo.Get(kind);
            button.Disabled = game.Stock[Resource.Wood] < info.WoodCost || game.Stock[Resource.Stone] < info.StoneCost;
            button.SetPressedNoSignal(kind == placing);
        }
    }

    private void ShowGroup(int index)
    {
        for (int i = 0; i < _groups.Count; i++) _groups[i].Cards.Visible = i == index;
        ResetSize();
    }

    private void AddCard(Container cards, StructureKind kind)
    {
        StructureInfo info = StructureInfo.Get(kind);
        Button button = Ui.AddToggle(cards, $"{Texts.Name(kind)}\n{Texts.Materials(info.WoodCost, info.StoneCost)}");
        button.CustomMinimumSize = CardSize;
        button.Icon = Sprites.CreateIcon(kind);
        button.IconAlignment = HorizontalAlignment.Center;
        button.VerticalIconAlignment = VerticalAlignment.Top;
        button.TooltipText = Texts.Description(kind);
        button.Pressed += () => KindChosen?.Invoke(kind);
        _buttons[kind] = button;
    }
}
