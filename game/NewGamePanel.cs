using System;
using System.Collections.Generic;
using Crownless.Simulation.World;
using Godot;

namespace Crownless;

/// <summary>Choice of the homeland before a new world is created. Darkens the game and catches all clicks.</summary>
public partial class NewGamePanel : ColorRect
{
    private static readonly Biome[] Homes = [Biome.Grassland, Biome.Snow, Biome.Desert];

    private readonly Dictionary<Biome, Button> _homes = [];
    private readonly LineEdit _seed = new();
    private Label _description = null!;
    private Button _disasters = null!;
    private Biome _home = Biome.Grassland;

    /// <summary>Homeland, whether disasters happen, and the number of the world or null for a random one.</summary>
    public event Action<Biome, bool, int?>? StartChosen;
    public event Action? CloseChosen;

    public override void _Ready()
    {
        Color = new Color(0, 0, 0, 0.6f);
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var center = new CenterContainer();
        AddChild(center);
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var panel = new PanelContainer();
        center.AddChild(panel);

        VBoxContainer rows = Ui.AddRows(panel);
        rows.AddThemeConstantOverride("separation", 8);
        Ui.AddTitle(rows, L.T("Found a village"));
        Ui.AddLabel(rows).Text = L.T("Homeland");
        var homes = new HBoxContainer();
        var group = new ButtonGroup();
        foreach (Biome home in Homes)
        {
            Button button = Ui.AddToggle(homes, Texts.Name(home), group);
            button.CustomMinimumSize = new Vector2(120, 0);
            button.Pressed += () =>
            {
                _home = home;
                ShowChoice();
            };
            _homes[home] = button;
        }
        rows.AddChild(homes);
        _description = Ui.AddLabel(rows);
        _description.CustomMinimumSize = new Vector2(420, 80);
        _description.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _disasters = Ui.AddToggle(rows, "");
        _disasters.ButtonPressed = true;
        _disasters.Toggled += _ => ShowChoice();
        _disasters.TooltipText = L.T("Epidemics, fires, droughts and snowstorms, from the second year on.");

        var seed = new HBoxContainer();
        Ui.AddLabel(seed).Text = L.T("World number");
        _seed.PlaceholderText = L.T("random");
        _seed.MaxLength = 9;
        _seed.CustomMinimumSize = new Vector2(140, 0);
        _seed.TooltipText = L.T("The same number always creates the same world.");
        seed.AddChild(_seed);
        rows.AddChild(seed);

        var buttons = new HBoxContainer();
        Ui.AddButton(buttons, L.T("Set out")).Pressed += () => StartChosen?.Invoke(_home, _disasters.ButtonPressed, int.TryParse(_seed.Text, out int number) && number >= 0 ? number : null);
        Ui.AddButton(buttons, L.T("Close")).Pressed += () => CloseChosen?.Invoke();
        rows.AddChild(buttons);
        ShowChoice();
        Visible = false;
    }

    public void Open()
    {
        _seed.Text = "";
        Visible = true;
    }

    private void ShowChoice()
    {
        foreach ((Biome home, Button button) in _homes) button.SetPressedNoSignal(home == _home);
        _description.Text = Texts.DescribeHome(_home);
        _disasters.Text = _disasters.ButtonPressed ? L.T("Disasters: on") : L.T("Disasters: off");
    }
}
