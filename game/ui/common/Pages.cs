using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Crownless;

/// <summary>A long list of clickable lines, a few at a time. Each line has something on the left and something on the right.</summary>
public partial class Pages : VBoxContainer
{
    public readonly record struct Line(int Id, string Left, string Right, Color Tint);

    private readonly int _size;
    private readonly Texture2D _icon;
    private readonly List<(Button Button, Label Right)> _lines = [];
    private readonly HBoxContainer _footer = new() { Alignment = AlignmentMode.Center };
    private Label _position = null!;
    private Button _back = null!, _next = null!;
    private IReadOnlyList<Line> _all = [];
    private int _page;

    public event Action<int>? Chosen;

    public Pages(int size, Texture2D icon) => (_size, _icon) = (size, icon);

    // Godot needs a constructor without parameters.
    private Pages() : this(0, new ImageTexture()) { }

    public override void _Ready()
    {
        AddThemeConstantOverride("separation", 3);
        for (int i = 0; i < _size; i++)
        {
            int index = i;
            Button button = Ui.AddButton(this, "");
            button.Icon = _icon;
            button.Alignment = HorizontalAlignment.Left;
            button.Pressed += () => Chosen?.Invoke(_all[_page * _size + index].Id);
            var right = new Label { MouseFilter = MouseFilterEnum.Ignore, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            right.AddThemeColorOverride("font_color", Style.Faint);
            button.AddChild(right);
            right.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            right.OffsetRight = -10;
            _lines.Add((button, right));
        }
        AddChild(_footer);
        _back = Ui.AddButton(_footer, "<");
        _back.Pressed += () => Turn(-1);
        _position = Ui.AddLabel(_footer);
        _next = Ui.AddButton(_footer, ">");
        _next.Pressed += () => Turn(1);
    }

    public void ShowLines(IEnumerable<Line> lines)
    {
        _all = lines.ToList();
        Refresh();
    }

    private void Turn(int direction)
    {
        _page += direction;
        Refresh();
    }

    private void Refresh()
    {
        int pages = Math.Max(1, (_all.Count + _size - 1) / _size);
        _page = Math.Clamp(_page, 0, pages - 1);
        for (int i = 0; i < _size; i++)
        {
            (Button button, Label right) = _lines[i];
            int index = _page * _size + i;
            // With several pages the list keeps its height, so that the arrows stay under the mouse.
            button.Visible = index < _all.Count || pages > 1;
            button.Modulate = index < _all.Count ? Colors.White : Colors.Transparent;
            button.Disabled = index >= _all.Count;
            if (index >= _all.Count) continue;
            Line line = _all[index];
            button.Text = line.Left;
            button.AddThemeColorOverride("icon_normal_color", line.Tint);
            button.AddThemeColorOverride("icon_hover_color", line.Tint);
            right.Text = line.Right;
        }
        _footer.Visible = pages > 1;
        _back.Disabled = _page == 0;
        _next.Disabled = _page == pages - 1;
        _position.Text = $"{_page + 1} / {pages}";
    }
}
