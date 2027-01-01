using System;
using System.Collections.Generic;
using Godot;

namespace Crownless;

/// <summary>Puffs of smoke that rise, grow and drift away. Made of whole pixels like everything else.</summary>
public partial class Smoke : Node2D
{
    private const float SecondsBetween = 0.45f, Lifetime = 3.4f;
    private const float Rise = 9f, Drift = 4.5f;

    private sealed class Puff
    {
        public float Age, X, Size;
    }

    private readonly List<Puff> _puffs = [];
    private float _untilNext = Random.Shared.NextSingle() * SecondsBetween;

    /// <summary>Whether new smoke rises. What is in the air drifts on.</summary>
    public bool IsActive { get; set; }

    public override void _Ready() => ZIndex = 1;

    public override void _Process(double delta)
    {
        if (WorldTime.Delta <= 0 || (!IsActive && _puffs.Count == 0)) return;
        if (!GetViewportRect().Grow(64).HasPoint(GetGlobalTransformWithCanvas().Origin))
        {
            _puffs.Clear();
            return;
        }
        float seconds = (float)WorldTime.Delta;
        foreach (Puff puff in _puffs) puff.Age += seconds;
        _puffs.RemoveAll(p => p.Age > Lifetime);
        _untilNext -= seconds;
        if (IsActive && _untilNext <= 0)
        {
            _untilNext = SecondsBetween * (0.7f + Random.Shared.NextSingle() * 0.6f);
            _puffs.Add(new Puff { X = Random.Shared.NextSingle() * 2 - 1, Size = 1.5f + Random.Shared.NextSingle() });
        }
        QueueRedraw();
    }

    public override void _Draw()
    {
        foreach (Puff puff in _puffs)
        {
            float part = puff.Age / Lifetime;
            float size = MathF.Round(puff.Size + part * 4f);
            var place = new Vector2(puff.X + Drift * puff.Age * (0.4f + part) + MathF.Sin(puff.Age * 2 + puff.X * 3), -Rise * puff.Age);
            float tone = 0.72f + part * 0.18f;
            var color = new Color(tone, tone, tone + 0.02f, 0.65f * (1 - part));
            Vector2 corner = (place - Vector2.One * size / 2).Round();
            // A cross of two rectangles looks round at this size.
            DrawRect(new Rect2(corner + new Vector2(1, 0), size - 2 > 0 ? size - 2 : 1, size), color);
            DrawRect(new Rect2(corner + new Vector2(0, 1), 1, Math.Max(1, size - 2)), color);
            DrawRect(new Rect2(corner + new Vector2(size - 1, 1), 1, Math.Max(1, size - 2)), color);
        }
    }
}
