using System;
using Godot;

namespace Crownless;

/// <summary>Flickering flames on a burning building. Drawn by code, the reference point is at the bottom centre.</summary>
public partial class Flames : Node2D
{
    private const int Tongues = 7;
    private const float Width = 26f;
    private const float MaxHeight = 24f;
    private const double FrameSeconds = 0.12;

    private static readonly Color[] Layers = [Color.FromHtml("c8371f"), Color.FromHtml("f07f1f"), Color.FromHtml("ffd45a")];

    private double _time;
    private int _frame;
    private float _strength;

    /// <summary>From 0 (out) to 1.</summary>
    public float Strength
    {
        get => _strength;
        set
        {
            _strength = value;
            Visible = value > 0;
        }
    }

    public override void _Process(double delta)
    {
        if (!Visible) return;
        _time += WorldTime.Delta;
        if (_time < FrameSeconds) return;
        _time = 0;
        _frame++;
        QueueRedraw();
    }

    public override void _Draw()
    {
        for (int layer = 0; layer < Layers.Length; layer++)
        {
            float part = 1f - layer * 0.32f;
            for (int i = 0; i < Tongues; i++)
            {
                float flicker = 0.55f + 0.45f * MathF.Abs(MathF.Sin(_frame * 1.7f + i * 2.3f));
                int height = (int)(MaxHeight * (0.35f + 0.65f * _strength) * flicker * part);
                int width = Math.Max(1, (int)(5 * part));
                float x = MathF.Round(-Width / 2 + (i + 0.5f) * Width / Tongues - width / 2f);
                // Two steps make a pointed tongue out of whole pixels.
                DrawRect(new Rect2(x, -height * 2 / 3 - 2, width, height * 2 / 3), Layers[layer]);
                DrawRect(new Rect2(x + width / 3, -height - 2, Math.Max(1, width / 2), height), Layers[layer]);
            }
        }
    }
}
