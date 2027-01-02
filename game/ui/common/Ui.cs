using System;
using Crownless.Simulation.Realms;
using Godot;

namespace Crownless;

/// <summary>Building blocks used by several displays.</summary>
public static class Ui
{
    public static readonly Color DangerColor = Color.FromHtml("ff8a70");

    /// <summary>Colours of the realms, in the order of their numbers.</summary>
    public static readonly Color[] RealmColors = [Color.FromHtml("4a86e8"), Color.FromHtml("d64541"), Color.FromHtml("3fae5a"), Color.FromHtml("a05ad6"), Color.FromHtml("e8b23a"), Color.FromHtml("35b8b0")];

    /// <summary>Colours of foreign kingdoms, by number. Your own realm can have none of them.</summary>
    public static readonly Color[] KingdomColors = [Color.FromHtml("f07f1f"), Color.FromHtml("d9dde2")];

    /// <summary>Some button was pressed, so that it can click.</summary>
    public static event Action? ButtonPressed;

    /// <summary>Distance of the displays to the edge of the screen, and to the bar at the top.</summary>
    public const int Edge = 8, TopSpace = 88;

    /// <summary>Space that the tabs at the bottom need.</summary>
    public const int TabSpace = 62;

    /// <summary>Width of the windows above the tabs, without their frame.</summary>
    public const int TabWidth = 430;

    /// <summary>Fills a panel with stacked rows and some margin.</summary>
    public static VBoxContainer AddRows(PanelContainer panel)
    {
        // At the end of a list the mouse wheel should not suddenly zoom the map.
        panel.MouseForcePassScrollEvents = false;
        var margin = new MarginContainer();
        foreach (string side in new[] { "left", "top", "right", "bottom" }) margin.AddThemeConstantOverride($"margin_{side}", 8);
        var rows = new VBoxContainer();
        margin.AddChild(rows);
        panel.AddChild(margin);
        return rows;
    }

    /// <summary>Darkens the whole screen, catches all clicks and puts a panel in the middle. Hidden at first.</summary>
    /// <returns>The rows of the panel.</returns>
    public static VBoxContainer AddOverlay(ColorRect cover)
    {
        cover.Color = new Color(0, 0, 0, 0.6f);
        cover.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        cover.Visible = false;
        var center = new CenterContainer();
        cover.AddChild(center);
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var panel = new PanelContainer();
        center.AddChild(panel);
        VBoxContainer rows = AddRows(panel);
        rows.AddThemeConstantOverride("separation", 8);
        return rows;
    }

    public static Label AddTitle(Container parent, string text = "")
    {
        var label = new Label { Text = text };
        label.AddThemeFontOverride("font", Style.TitleFont);
        label.AddThemeFontSizeOverride("font_size", Style.TitleSize);
        label.AddThemeColorOverride("font_color", Style.Gold);
        parent.AddChild(label);
        return label;
    }

    /// <summary>A title with room for the picture of a ruler beside it, see <see cref="ShowRuler"/>.</summary>
    public static Label AddTitle(Container parent, out TextureRect portrait)
    {
        var row = new HBoxContainer();
        parent.AddChild(row);
        portrait = Icons.Add(row, null);
        portrait.Visible = false;
        return AddTitle(row);
    }

    /// <param name="ruler">Null hides the picture.</param>
    public static void ShowRuler(TextureRect portrait, Ruler? ruler)
    {
        portrait.Visible = ruler is not null;
        if (ruler is null) return;
        portrait.Texture = Sprites.GetPortrait(ruler);
        portrait.TooltipText = Texts.Title(ruler);
    }

    public static Label AddLabel(Container parent)
    {
        var label = new Label();
        parent.AddChild(label);
        return label;
    }

    public static Button AddButton(Container parent, string text)
    {
        // Without focus, otherwise the space bar would trigger the last clicked button.
        var button = new Button { Text = text, FocusMode = Control.FocusModeEnum.None };
        button.Pressed += () => ButtonPressed?.Invoke();
        parent.AddChild(button);
        return button;
    }

    public static Button AddToggle(Container parent, string text, ButtonGroup? group = null)
    {
        Button button = AddButton(parent, text);
        button.ToggleMode = true;
        button.ButtonGroup = group;
        return button;
    }

    /// <summary>Text that is readable on any background and catches no clicks.</summary>
    public static Label CreateShadowLabel()
    {
        var label = new Label { MouseFilter = Control.MouseFilterEnum.Ignore, HorizontalAlignment = HorizontalAlignment.Center };
        label.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0.85f));
        label.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.85f));
        label.AddThemeConstantOverride("outline_size", 6);
        return label;
    }

    public static void PlaceTopRight(Control control)
    {
        control.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight);
        control.GrowHorizontal = Control.GrowDirection.Begin;
        control.OffsetTop = TopSpace;
        control.OffsetRight = -Edge;
    }

    public static void PlaceBottomRight(Control control)
    {
        control.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomRight);
        control.GrowHorizontal = Control.GrowDirection.Begin;
        control.GrowVertical = Control.GrowDirection.Begin;
        control.OffsetRight = -Edge;
        control.OffsetBottom = -Edge;
    }

    /// <summary>At the bottom centre, but above the tabs.</summary>
    public static void PlaceBottomCenter(Control control)
    {
        control.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterBottom);
        control.GrowHorizontal = Control.GrowDirection.Both;
        control.GrowVertical = Control.GrowDirection.Begin;
        control.OffsetBottom = -TabSpace;
    }
}
