using System;
using System.Collections.Generic;
using System.Linq;
using Crownless.Simulation;
using Crownless.Simulation.Economy;
using Crownless.Simulation.World;
using Godot;
using Resource = Crownless.Simulation.Economy.Resource;

namespace Crownless;

/// <summary>The build menu with all buildings the player can place.</summary>
public partial class BuildPanel : PanelContainer
{
    /// <summary>Small enough for the whole list to fit on the screen.</summary>
    private const int FontSize = 13;
    private const int IconWidth = 26;

    private readonly Dictionary<StructureKind, Button> _buttons = [];

    public event Action<StructureKind>? KindChosen;

    public override void _Ready()
    {
        VBoxContainer rows = Ui.AddRows(this);
        var grid = new GridContainer { Columns = 3 };
        grid.AddThemeConstantOverride("v_separation", 2);
        rows.AddChild(grid);
        foreach (StructureKind kind in Enum.GetValues<StructureKind>().Where(k => StructureInfo.Get(k).CanBuild))
        {
            StructureInfo info = StructureInfo.Get(kind);
            Button button = Ui.AddToggle(grid, $"{Texts.Name(kind)}\n{Texts.Materials(info.WoodCost, info.StoneCost)}");
            button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            button.Icon = Sprites.CreateIcon(kind);
            button.Alignment = HorizontalAlignment.Left;
            button.AddThemeFontSizeOverride("font_size", FontSize);
            button.AddThemeConstantOverride("line_spacing", -4);
            button.AddThemeConstantOverride("icon_max_width", IconWidth);
            button.TooltipText = Texts.Description(kind);
            button.Pressed += () => KindChosen?.Invoke(kind);
            _buttons[kind] = button;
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
}
