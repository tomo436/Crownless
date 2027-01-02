using System;
using Godot;

namespace Crownless;

/// <summary>Free camera with fixed zoom levels that stays within the world.</summary>
public partial class GameCamera : Camera2D
{
    private const float PixelsPerSecond = 900f;
    public const int DefaultZoomLevel = 5;

    // Whole numbers only from 1 on, so that all pixels stay the same size.
    private static readonly float[] ZoomLevels = [0.25f, 0.5f, 1f, 2f, 3f, 4f, 6f, 8f];

    private Vector2 _target;
    private Vector2 _worldSize;
    private int _zoomLevel = DefaultZoomLevel;

    private float Scaling => ZoomLevels[_zoomLevel];

    /// <summary>The part of the world the screen currently shows.</summary>
    public Rect2 VisibleWorld => GetCanvasTransform().AffineInverse() * GetViewportRect();

    public Vector2 ToWorld(Vector2 screenPosition) => GetCanvasTransform().AffineInverse() * screenPosition;

    public void SetBounds(Vector2 worldSize) => _worldSize = worldSize;

    public void JumpTo(Vector2 position)
    {
        _target = position;
        Apply();
    }

    public void SetZoomLevel(int level)
    {
        _zoomLevel = Math.Clamp(level, 0, ZoomLevels.Length - 1);
        Apply();
    }

    public override void _Ready()
    {
        GetViewport().SizeChanged += Apply;
        Apply();
    }

    public override void _ExitTree() => GetViewport().SizeChanged -= Apply;

    public override void _Process(double delta)
    {
        if (GetViewport().GuiGetFocusOwner() is LineEdit) return;
        var direction = new Vector2(
            Axis(Key.A, Key.Left, Key.D, Key.Right),
            Axis(Key.W, Key.Up, Key.S, Key.Down));
        if (direction == Vector2.Zero) return;

        JumpTo(_target + direction.Normalized() * PixelsPerSecond * (float)delta / Scaling);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMouseMotion motion
                when (motion.ButtonMask & (MouseButtonMask.Right | MouseButtonMask.Middle)) != 0:
                JumpTo(_target - motion.Relative / Scaling);
                break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp } wheel:
                ZoomAt(wheel.Position, _zoomLevel + 1);
                break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelDown } wheel:
                ZoomAt(wheel.Position, _zoomLevel - 1);
                break;
        }
    }

    /// <summary>Zooms so that the place under the mouse stays where it is.</summary>
    private void ZoomAt(Vector2 mouse, int level)
    {
        Vector2 fromCenter = mouse - GetViewportRect().Size / 2f;
        Vector2 worldPoint = _target + fromCenter / Scaling;
        _zoomLevel = Math.Clamp(level, 0, ZoomLevels.Length - 1);
        JumpTo(worldPoint - fromCenter / Scaling);
    }

    private void Apply()
    {
        if (!IsInsideTree()) return;

        Vector2 halfView = GetViewportRect().Size / 2f / Scaling;
        _target = new Vector2(
            Limit(_target.X, halfView.X, _worldSize.X),
            Limit(_target.Y, halfView.Y, _worldSize.Y));

        Zoom = new Vector2(Scaling, Scaling);
        // The edge of the image has to lie exactly on a screen pixel, otherwise the tiles flicker when moving.
        Vector2 halfScreen = GetViewportRect().Size / 2f;
        Position = ((_target * Scaling - halfScreen).Round() + halfScreen) / Scaling;
    }

    private static float Limit(float value, float halfView, float worldSize) =>
        halfView * 2f >= worldSize ? worldSize / 2f : Math.Clamp(value, halfView, worldSize - halfView);

    private static float Axis(Key negative, Key negativeAlt, Key positive, Key positiveAlt)
    {
        bool minus = Input.IsPhysicalKeyPressed(negative) || Input.IsPhysicalKeyPressed(negativeAlt);
        bool plus = Input.IsPhysicalKeyPressed(positive) || Input.IsPhysicalKeyPressed(positiveAlt);
        return (plus ? 1f : 0f) - (minus ? 1f : 0f);
    }
}
