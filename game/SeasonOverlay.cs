using System;
using Crownless.Simulation;
using Crownless.Simulation.Time;
using Crownless.Simulation.World;
using Godot;

namespace Crownless;

/// <summary>What is in the air: petals in spring, leaves in autumn, snow in winter and a shower now and then. Only for show.</summary>
public partial class SeasonOverlay : Control
{
    private const int Most = 90;
    private const float FadePerSecond = 0.35f;
    private const int ShowerPercent = 16;

    private enum Air { Clear, Petals, Leaves, Snow, Rain }

    private static readonly Color[] Petals = [Color.FromHtml("f4c3d6"), Color.FromHtml("e88fb4"), Color.FromHtml("fbe7ef")];
    private static readonly Color[] Leaves = [Color.FromHtml("d67a2c"), Color.FromHtml("dbab3e"), Color.FromHtml("a8622a")];

    private Air _air, _next;
    private float _strength, _time;

    /// <summary>Everything stands still while the game is paused.</summary>
    public bool IsMoving { get; set; } = true;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    }

    /// <param name="biome">Where the camera is looking.</param>
    public void ShowState(GameState game, Biome biome)
    {
        GameDate date = game.Date;
        long day = date.Tick / GameDate.TicksPerDay;
        // The same showers in every game of this world
        bool isShower = (day * 7919 + game.Map.Seed * 31) % 100 < ShowerPercent && date.Tick % GameDate.TicksPerDay > 60 && !game.IsDrought;
        _next = game.IsStorm ? Air.Clear
            : biome == Biome.Snow || date.Season == Season.Winter && biome != Biome.Desert ? Air.Snow
            : biome == Biome.Desert ? Air.Clear
            : isShower ? Air.Rain
            : date.Season switch { Season.Spring => Air.Petals, Season.Autumn => Air.Leaves, _ => Air.Clear };
    }

    public override void _Process(double delta)
    {
        // What was in the air before has to be gone first.
        bool isChanging = _air != _next;
        _strength = Mathf.MoveToward(_strength, isChanging || _air == Air.Clear ? 0 : 1, (float)delta * FadePerSecond * (isChanging ? 2 : 1));
        if (isChanging && _strength <= 0) _air = _next;
        Visible = _strength > 0 && _air != Air.Clear;
        if (!Visible) return;
        if (IsMoving) _time += (float)Math.Min(delta, 0.1);
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_air == Air.Rain) DrawRect(new Rect2(Vector2.Zero, Size), new Color(0.2f, 0.26f, 0.4f, 0.16f * _strength));
        // Moves along with the land, so that it seems to be part of the world.
        Transform2D camera = GetViewport().CanvasTransform;
        int count = _air switch { Air.Snow => Most, Air.Rain => Most, Air.Petals => 16, _ => 26 };
        for (int i = 0; i < count; i++)
        {
            float own = 0.6f + i * 7 % 10 / 12f;
            (float across, float down) = _air switch { Air.Rain => (-130f, 620f), Air.Snow => (-22f, 46f), Air.Petals => (34f, 24f), _ => (30f, 40f) };
            float sway = _air == Air.Rain ? 0 : 14 * MathF.Sin(_time * own * 1.6f + i);
            float x = Mathf.PosMod(i * 173.3f + camera.Origin.X + across * own * _time + sway, Size.X);
            float y = Mathf.PosMod(i * 97.7f + camera.Origin.Y + down * own * _time, Size.Y);
            switch (_air)
            {
                case Air.Rain:
                    DrawLine(new Vector2(x, y), new Vector2(x - 3, y + 14), new Color(0.75f, 0.85f, 1f, 0.4f * _strength), 1.5f);
                    break;
                case Air.Snow:
                    DrawRect(new Rect2(x, y, 2 + i % 3, 2 + i % 3), new Color(1, 1, 1, 0.8f * _strength));
                    break;
                default:
                    Color color = (_air == Air.Petals ? Petals : Leaves)[i % 3];
                    bool isTurned = MathF.Sin(_time * 3 * own + i) > 0;
                    DrawRect(new Rect2(x, y, isTurned ? 6 : 3, isTurned ? 3 : 6), color with { A = 0.9f * _strength });
                    break;
            }
        }
    }
}
