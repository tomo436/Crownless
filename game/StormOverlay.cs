using System;
using Godot;

namespace Crownless;

/// <summary>Snow driving across the screen during a snowstorm. Drawn by code and transparent for the mouse.</summary>
public partial class StormOverlay : Control
{
    private const int Flakes = 220;
    private const float Speed = 420f;
    private const float FadePerSecond = 0.6f;

    private float _strength, _time;

    /// <summary>Whether the storm is raging. It comes and goes gently.</summary>
    public bool IsActive { get; set; }

    /// <summary>The snow stands still while the game is paused.</summary>
    public bool IsMoving { get; set; } = true;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Visible = false;
    }

    public override void _Process(double delta)
    {
        _strength = Mathf.MoveToward(_strength, IsActive ? 1 : 0, (float)delta * FadePerSecond);
        Visible = _strength > 0;
        if (!Visible) return;
        if (IsMoving) _time += (float)delta;
        QueueRedraw();
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), new Color(0.42f, 0.5f, 0.65f, 0.3f * _strength));
        for (int i = 0; i < Flakes; i++)
        {
            // Every flake keeps its own speed and size.
            float own = 0.6f + i * 7 % 10 / 10f;
            float x = Mathf.PosMod(i * 137.5f - _time * Speed * own, Size.X), y = Mathf.PosMod(i * 71.3f + _time * Speed * 0.45f * own, Size.Y);
            float size = 2 + i % 3;
            DrawRect(new Rect2(x, y, size * 1.6f, size), new Color(1, 1, 1, 0.75f * _strength));
        }
    }
}
