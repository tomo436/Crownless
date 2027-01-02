using System;
using System.Collections.Generic;
using Crownless.Simulation.World;
using Godot;

namespace Crownless;

/// <summary>A building with everything that makes it look lived in: a shadow, smoke, light at night and small things next to it.</summary>
public partial class BuildingSprite : Sprite2D
{
    private static readonly Shader RoofShader = GD.Load<Shader>("res://game/world/buildings/roof.gdshader");

    /// <summary>Shared by all buildings, because snow lies everywhere or nowhere.</summary>
    private static readonly Dictionary<bool, ShaderMaterial> Roofs = [];

    private readonly Shadow _shadow = new() { ShowBehindParent = true };
    private readonly Smoke _smoke = new();
    private readonly Glow _glow = new();
    private readonly List<Sprite2D> _props = [];
    private (Texture2D?, Rect2) _shown;

    /// <summary>Something burns inside that should be visible as smoke.</summary>
    public bool IsSmoking { set => _smoke.IsActive = value; }

    /// <summary>How brightly the building shines at night, from 0 to 1.</summary>
    public float Light { set => _glow.Strength = value; }

    /// <summary>Whether it throws a shadow. Flat things like the fire do not.</summary>
    public bool HasShadow { set => _shadow.Visible = value; }

    public override void _Ready()
    {
        AddChild(_shadow);
        AddChild(_smoke);
        AddChild(_glow);
    }

    /// <summary>Puts snow on the roof and on everything around it, or takes it away.</summary>
    public void ShowSnow(bool isSnowy)
    {
        ShaderMaterial roof = GetRoof(isSnowy);
        if (Material == roof) return;
        Material = roof;
        foreach (Sprite2D prop in _props) prop.Material = roof;
    }

    private static ShaderMaterial GetRoof(bool isSnowy)
    {
        if (Roofs.TryGetValue(isSnowy, out ShaderMaterial? known)) return known;
        var material = new ShaderMaterial { Shader = RoofShader };
        material.SetShaderParameter("is_snowy", isSnowy);
        return Roofs[isSnowy] = material;
    }

    /// <summary>Has to follow every change of the picture, so that shadow and chimney fit to it.</summary>
    public void Refresh()
    {
        if (_shown == (Texture, RegionRect)) return;
        _shown = (Texture, RegionRect);
        _shadow.Show(Texture, RegionRect);
        _smoke.Position = Sprites.FindChimney(Texture, RegionRect);
    }

    public void SetProps(StructureKind kind, int number, Func<Vector2, bool> isFree)
    {
        foreach (Sprite2D prop in _props) prop.QueueFree();
        _props.Clear();
        foreach ((Prop prop, Vector2 place) in Props.Choose(kind, number))
        {
            if (!isFree(Position + place)) continue;
            // Next to the building and not its child, so that people can walk in front of it and behind it.
            Sprite2D sprite = Props.Create(prop);
            sprite.Position = Position + place;
            sprite.Material = Material;
            GetParent().AddChild(sprite);
            _props.Add(sprite);
        }
    }

    /// <summary>Removes the building with everything around it.</summary>
    public void Remove()
    {
        foreach (Sprite2D prop in _props) prop.QueueFree();
        QueueFree();
    }
}

/// <summary>Shadow of a picture that stands on the ground. The light comes from the top left.</summary>
public partial class Shadow : Node2D
{
    private static readonly Color Tone = new(0.07f, 0.06f, 0.14f, 0.3f);

    private Texture2D? _texture;
    private Rect2 _region;

    public Shadow() => Transform = new Transform2D(new Vector2(1, 0), new Vector2(-0.75f, 0.42f), new Vector2(0, -2));

    public void Show(Texture2D? texture, Rect2 region)
    {
        (_texture, _region) = (texture, region);
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_texture is not null) DrawTextureRectRegion(_texture, new Rect2(-_region.Size.X / 2, -_region.Size.Y, _region.Size), _region, new Color(0, 0, 0, Tone.A));
    }
}
