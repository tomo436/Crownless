using System;
using Godot;

namespace Crownless;

/// <summary>Warm light of a fire or a window. It flickers a little and only shows when it is dark.</summary>
public partial class Glow : Node2D
{
    private const int Radius = 40;
    private const int Steps = 7;

    private static readonly Color Warm = Color.FromHtml("ff9a3c");
    private static Texture2D? _picture;
    private float _time = Random.Shared.NextSingle() * 10;

    /// <summary>From 0 (out) to 1.</summary>
    public float Strength { get; set; }

    public override void _Ready()
    {
        Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
        ZIndex = 1;
    }

    public override void _Process(double delta)
    {
        float light = Strength * DayLight.Darkness;
        bool isVisible = light > 0.02f;
        if (Visible != isVisible) Visible = isVisible;
        if (!isVisible) return;
        _time += (float)WorldTime.Delta;
        float flicker = 0.9f + 0.1f * MathF.Sin(_time * 7) * MathF.Sin(_time * 3.1f);
        Modulate = new Color(Warm.R, Warm.G, Warm.B, light * 1.15f * flicker);
    }

    public override void _Draw() => DrawTexture(_picture ??= CreatePicture(), new Vector2(-Radius, -Radius - 10));

    /// <summary>Rings that fade towards the edge.</summary>
    private static Texture2D CreatePicture()
    {
        Image image = Image.CreateEmpty(Radius * 2, Radius * 2, false, Image.Format.Rgba8);
        for (int y = 0; y < Radius * 2; y++)
        {
            for (int x = 0; x < Radius * 2; x++)
            {
                float distance = new Vector2(x + 0.5f - Radius, (y + 0.5f - Radius) * 1.25f).Length() / Radius;
                float ring = MathF.Ceiling((1 - distance) * Steps) / Steps;
                if (ring > 0) image.SetPixel(x, y, new Color(1, 1, 1, ring * ring * 0.8f));
            }
        }
        return ImageTexture.CreateFromImage(image);
    }
}
