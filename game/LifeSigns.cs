using System;
using System.Collections.Generic;
using System.Linq;
using Crownless.Simulation;
using Crownless.Simulation.People;
using Crownless.Simulation.World;
using Godot;

namespace Crownless;

/// <summary>Small signs of life: chips and sparks at work, leaves of a falling tree, and what people feel.</summary>
public partial class LifeSigns : Node2D
{
    private const float Gravity = 70f;
    private const float SecondsBetweenChips = 0.55f, SecondsBetweenMoods = 1.1f, MoodSeconds = 1.8f;
    private const float Happy = 75f, Unhappy = 35f;

    private static readonly Dictionary<Mood, Texture2D> Pictures = [];

    private readonly List<Chip> _chips = [];
    private readonly List<(int PersonId, Mood Mood, float Age)> _moods = [];
    private float _untilChips, _untilMood;

    private enum Mood { Heart, Sleep, Food, Music, Talk, Sad }

    private sealed class Chip
    {
        public Vector2 Place, Speed;
        public required Color Color;
        public float Age, Lifetime, Ground;
    }

    public override void _Ready() => ZIndex = 1;

    /// <summary>The leaves of a tree that was just felled.</summary>
    public void Fell(Vector2 foot, Color leaves)
    {
        if (!IsVisibleAt(foot)) return;
        for (int i = 0; i < 16; i++) Add(foot + new Vector2(Random.Shared.Next(-9, 10), Random.Shared.Next(-28, -8)), foot.Y, i % 3 == 0 ? leaves.Darkened(0.2f) : leaves, 14, 1.3f);
    }

    /// <param name="isMoving">Nobody works while the game is paused.</param>
    public void Show(GameState game, Func<int, Vector2?> findPerson, bool isMoving, double delta)
    {
        float seconds = (float)delta;
        if (isMoving)
        {
            Work(game, findPerson, seconds);
            Feel(game, findPerson, seconds);
        }
        if (_chips.Count == 0 && _moods.Count == 0) return;
        foreach (Chip chip in _chips)
        {
            chip.Age += seconds;
            chip.Speed += new Vector2(0, Gravity * seconds);
            chip.Place += chip.Speed * seconds;
            if (chip.Place.Y > chip.Ground) (chip.Place.Y, chip.Speed) = (chip.Ground, Vector2.Zero);
        }
        _chips.RemoveAll(c => c.Age > c.Lifetime);
        for (int i = 0; i < _moods.Count; i++) _moods[i] = _moods[i] with { Age = _moods[i].Age + seconds };
        _moods.RemoveAll(m => m.Age > MoodSeconds || findPerson(m.PersonId) is null);
        _places.Clear();
        foreach ((int id, _, _) in _moods) _places[id] = findPerson(id)!.Value;
        QueueRedraw();
    }

    private readonly Dictionary<int, Vector2> _places = [];

    public override void _Draw()
    {
        foreach (Chip chip in _chips) DrawRect(new Rect2(chip.Place.Round(), Vector2.One), chip.Color);
        foreach ((int id, Mood mood, float age) in _moods)
        {
            Texture2D picture = GetPicture(mood);
            float alpha = Math.Clamp((MoodSeconds - age) * 2, 0, 1);
            DrawTexture(picture, (_places[id] + new Vector2(-picture.GetWidth() / 2f, -20 - picture.GetHeight() - age * 3)).Round(), new Color(1, 1, 1, alpha));
        }
    }

    private bool IsVisibleAt(Vector2 place) => GetViewportRect().HasPoint(GetCanvasTransform() * place);

    private void Add(Vector2 place, float ground, Color color, float speed, float lifetime) => _chips.Add(new Chip
    {
        Place = place,
        Ground = ground,
        Color = color,
        Lifetime = lifetime,
        Speed = new Vector2(Random.Shared.NextSingle() * 2 - 1, -Random.Shared.NextSingle() * 1.6f) * speed,
    });

    /// <summary>Everyone at work makes a little mess.</summary>
    private void Work(GameState game, Func<int, Vector2?> findPerson, float seconds)
    {
        _untilChips -= seconds;
        if (_untilChips > 0) return;
        _untilChips = SecondsBetweenChips;
        foreach (Resident person in game.Residents)
        {
            if (person.Activity is not (Activity.Working or Activity.Training) || Random.Shared.Next(3) == 0) continue;
            if (findPerson(person.Id) is not { } feet || !IsVisibleAt(feet)) continue;
            Color[] colors = GetChips(person.Activity == Activity.Training ? StructureKind.Barracks : game.Map.FindStructure(person.EmployerId ?? 0)?.Kind);
            int count = 2 + Random.Shared.Next(3);
            for (int i = 0; i < count; i++) Add(feet + new Vector2(Random.Shared.Next(-5, 6), -6), feet.Y + 1, colors[Random.Shared.Next(colors.Length)], 22, 0.7f);
        }
    }

    private static Color[] GetChips(StructureKind? kind) => kind switch
    {
        StructureKind.Quarry or StructureKind.Mine => [Color.FromHtml("a3a1a6"), Color.FromHtml("7b7983")],
        StructureKind.Smithy or StructureKind.CharcoalKiln => [Color.FromHtml("ffd45a"), Color.FromHtml("f07f1f")],
        StructureKind.Farmhouse => [Color.FromHtml("8a6038"), Color.FromHtml("74b550")],
        StructureKind.Bakery or StructureKind.Weaver or StructureKind.Pasture => [Color.FromHtml("efe6d0"), Color.FromHtml("d9cba6")],
        StructureKind.Healer => [Color.FromHtml("8fc24a")],
        StructureKind.Barracks => [Color.FromHtml("b48f5b")],
        _ => [Color.FromHtml("c4945c"), Color.FromHtml("8a5a3b")],
    };

    /// <summary>Now and then somebody in the picture shows how they feel.</summary>
    private void Feel(GameState game, Func<int, Vector2?> findPerson, float seconds)
    {
        _untilMood -= seconds;
        if (_untilMood > 0) return;
        _untilMood = SecondsBetweenMoods;
        List<Resident> seen = game.Residents.Where(r => _moods.All(m => m.PersonId != r.Id) && findPerson(r.Id) is { } place && IsVisibleAt(place)).ToList();
        if (seen.Count == 0) return;
        Resident person = seen[Random.Shared.Next(seen.Count)];
        Mood? mood = person.Activity switch
        {
            Activity.Eating => Mood.Food,
            Activity.Resting => Mood.Sleep,
            Activity.Talking => Mood.Talk,
            Activity.Idle or Activity.Strolling or Activity.Warming => person.Contentment < Unhappy ? Mood.Sad : person.Contentment < Happy ? null : Random.Shared.Next(2) == 0 ? Mood.Heart : Mood.Music,
            _ => null,
        };
        if (mood is { } feeling) _moods.Add((person.Id, feeling, 0));
    }

    private static Texture2D GetPicture(Mood mood)
    {
        if (Pictures.TryGetValue(mood, out Texture2D? known)) return known;
        string[] rows = mood switch
        {
            Mood.Heart => [".o.o.", "orror", "orrro", ".oro.", "..o.."],
            Mood.Sleep => ["wwwww", "...w.", "..w..", ".w...", "wwwww"],
            Mood.Food => [".ooooo.", "oYyYyYo", "oyyyyyo", ".ooooo."],
            Mood.Music => ["..www", "..w.w", "..w.w", "www.w", "wwwww", "...ww"],
            Mood.Talk => [".wwwww.", "wowowow", ".wwwww.", "..w...."],
            _ => [".uuuuu.", "uouuuou", "uuuuuuu", "uuooouu", "uouuuou", ".uuuuu."],
        };
        Image image = Image.CreateEmpty(rows[0].Length, rows.Length, false, Image.Format.Rgba8);
        for (int y = 0; y < rows.Length; y++)
        {
            for (int x = 0; x < rows[y].Length; x++)
            {
                Color? color = rows[y][x] switch
                {
                    'r' => Color.FromHtml("e2504a"),
                    'w' => Colors.White,
                    'y' => Color.FromHtml("cf9d45"),
                    'Y' => Color.FromHtml("f2cb5c"),
                    'u' => Color.FromHtml("8fa8d8"),
                    'o' => Palettes.Outline,
                    _ => null,
                };
                if (color is { } tone) image.SetPixel(x, y, tone);
            }
        }
        return Pictures[mood] = ImageTexture.CreateFromImage(image);
    }
}
