using System;
using System.Collections.Generic;
using Crownless.Simulation.Time;
using Crownless.Simulation.World;
using Godot;

namespace Crownless;

/// <summary>Harmless animals. They are only for show, unlike the wolves and bears of the simulation.</summary>
public enum Critter
{
    Sheep,
    Chicken,
    Deer,
    Rabbit,
    Duck,
    Butterfly,
    Bird,
}

/// <summary>Wild animals around the village. Only as many as fit into the picture exist, and they run from people.</summary>
public partial class Critters : Node2D
{
    /// <summary>Further out the animals would be too small to see.</summary>
    private const float SmallestZoom = 2f;
    private const float Margin = 40f, FleeDistance = 44f;
    private const float SecondsBetweenBirds = 16f;

    private static readonly Dictionary<(Critter, int), Texture2D> Pictures = [];

    /// <summary>How many of a kind there are at most, and how fast they are in pixels per second.</summary>
    private static readonly (Critter Kind, int Count, float Pace)[] Wild =
        [(Critter.Deer, 3, 11f), (Critter.Rabbit, 5, 16f), (Critter.Duck, 5, 5f), (Critter.Butterfly, 6, 12f)];

    private readonly WorldMap _map;
    private readonly List<Animal> _animals = [];
    private readonly List<Animal> _birds = [];
    private double _untilSearch;
    private double _untilBirds = 3;
    private float _time;

    private sealed class Animal
    {
        public required Critter Kind { get; init; }
        public required Sprite2D Sprite { get; init; }
        public required float Pace { get; init; }
        public Vector2 Place, Goal;
        public double Rest;
        public float Phase, Fear;
    }

    public Critters(WorldMap map) => _map = map;

    // Godot needs a constructor without parameters.
    private Critters() : this(new WorldMap(1, 1, 0)) { }

    public override void _Ready() => YSortEnabled = true;

    /// <summary>An animal that looks to the right. The reference point is at the bottom centre.</summary>
    public static Sprite2D Create(Critter kind, int variant)
    {
        Texture2D picture = GetPicture(kind, variant);
        return new Sprite2D { Texture = picture, Centered = false, Offset = new Vector2(-picture.GetWidth() / 2, -picture.GetHeight()) };
    }

    /// <param name="people">Where people are, in world pixels.</param>
    public void Show(Season season, IReadOnlyList<Vector2> people, double delta)
    {
        bool isClose = GetCanvasTransform().Scale.X >= SmallestZoom;
        Rect2 visible = (GetCanvasTransform().AffineInverse() * GetViewportRect()).Grow(Margin);
        _time += (float)delta;
        Remove(_animals, a => !isClose || !visible.HasPoint(a.Place) || a.Kind == Critter.Butterfly && season == Season.Winter);
        Remove(_birds, b => !isClose || !visible.Grow(Margin).HasPoint(b.Place));
        if (!isClose || delta <= 0) return;

        _untilSearch -= delta;
        if (_untilSearch <= 0)
        {
            _untilSearch = 0.4;
            foreach ((Critter kind, int count, float pace) in Wild)
            {
                if (kind == Critter.Butterfly && season == Season.Winter || kind == Critter.Duck && season == Season.Winter) continue;
                if (_animals.FindAll(a => a.Kind == kind).Count >= count) continue;
                var place = visible.Position + new Vector2(Random.Shared.NextSingle(), Random.Shared.NextSingle()) * visible.Size;
                if (!IsHome(kind, place) || IsNearPeople(place, people, FleeDistance * 1.5f)) continue;
                _animals.Add(AddAnimal(kind, place, pace));
            }
        }
        foreach (Animal animal in _animals) Move(animal, people, (float)delta);
        MoveBirds(visible, season, delta);
    }

    private void Remove(List<Animal> animals, Predicate<Animal> isGone)
    {
        foreach (Animal animal in animals.FindAll(isGone))
        {
            animal.Sprite.QueueFree();
            animals.Remove(animal);
        }
    }

    private Animal AddAnimal(Critter kind, Vector2 place, float pace)
    {
        Sprite2D sprite = Create(kind, Random.Shared.Next(3));
        if (kind is Critter.Bird or Critter.Butterfly) sprite.ZIndex = 2;
        AddChild(sprite);
        return new Animal { Kind = kind, Sprite = sprite, Pace = pace, Place = place, Goal = place, Phase = Random.Shared.NextSingle() * 6 };
    }

    private static bool IsNearPeople(Vector2 place, IReadOnlyList<Vector2> people, float distance)
    {
        foreach (Vector2 person in people)
        {
            if (person.DistanceSquaredTo(place) < distance * distance) return true;
        }
        return false;
    }

    /// <summary>Whether this kind of animal lives at this place.</summary>
    private bool IsHome(Critter kind, Vector2 place)
    {
        TilePos tile = WorldView.ToTile(place);
        if (!_map.Contains(tile.X, tile.Y)) return false;
        Terrain terrain = _map.GetTerrain(tile.X, tile.Y);
        Biome biome = _map.GetBiome(tile);
        return kind switch
        {
            Critter.Duck => terrain == Terrain.ShallowWater && biome != Biome.Snow,
            Critter.Butterfly => terrain == Terrain.Grass && biome == Biome.Grassland,
            _ => terrain is Terrain.Grass or Terrain.ForestFloor && biome != Biome.Desert && !_map.HasTree(tile.X, tile.Y) && _map.IsWalkable(tile),
        };
    }

    private void Move(Animal animal, IReadOnlyList<Vector2> people, float delta)
    {
        bool isShy = animal.Kind is Critter.Deer or Critter.Rabbit;
        if (isShy && IsNearPeople(animal.Place, people, FleeDistance))
        {
            animal.Fear = 2.5f;
            animal.Rest = 0;
            if (animal.Place == animal.Goal) animal.Goal = FindGoal(animal, 90) ?? animal.Goal;
        }
        animal.Fear = Math.Max(0, animal.Fear - delta);
        if (animal.Place != animal.Goal)
        {
            animal.Sprite.FlipH = animal.Goal.X < animal.Place.X;
            animal.Place = animal.Place.MoveToward(animal.Goal, animal.Pace * (animal.Fear > 0 ? 4 : 1) * delta);
        }
        else if ((animal.Rest -= delta) <= 0)
        {
            animal.Rest = animal.Kind == Critter.Butterfly ? 0 : 1 + Random.Shared.NextDouble() * 6;
            animal.Goal = FindGoal(animal, animal.Kind == Critter.Butterfly ? 30 : 60) ?? animal.Goal;
        }

        float height = animal.Kind switch
        {
            Critter.Butterfly => 9 + 3 * MathF.Sin(_time * 5 + animal.Phase),
            Critter.Rabbit when animal.Place != animal.Goal => 3 * MathF.Abs(MathF.Sin(_time * 9 + animal.Phase)),
            Critter.Deer when animal.Fear > 0 => 4 * MathF.Abs(MathF.Sin(_time * 7 + animal.Phase)),
            Critter.Duck => 0.6f * MathF.Sin(_time * 2 + animal.Phase),
            _ => 0,
        };
        animal.Sprite.Position = (animal.Place - new Vector2(0, height)).Round();
        // The wings of a butterfly open and close.
        if (animal.Kind == Critter.Butterfly) animal.Sprite.Scale = new Vector2(MathF.Sin(_time * 14 + animal.Phase) > 0 ? 1 : 0.4f, 1);
    }

    private Vector2? FindGoal(Animal animal, float distance)
    {
        for (int i = 0; i < 5; i++)
        {
            Vector2 goal = animal.Place + new Vector2(Random.Shared.NextSingle() * 2 - 1, Random.Shared.NextSingle() * 2 - 1) * distance;
            // Halfway as well, so that nobody walks through a house or across the land.
            if (IsHome(animal.Kind, goal) && IsHome(animal.Kind, animal.Place.Lerp(goal, 0.5f))) return goal;
        }
        return null;
    }

    /// <summary>Now and then a small flock crosses the picture.</summary>
    private void MoveBirds(Rect2 visible, Season season, double delta)
    {
        _untilBirds -= delta;
        if (_untilBirds <= 0 && _birds.Count == 0)
        {
            _untilBirds = SecondsBetweenBirds * (0.5 + Random.Shared.NextDouble()) * (season == Season.Winter ? 2 : 1);
            bool isEastward = Random.Shared.Next(2) == 0;
            var start = new Vector2(isEastward ? visible.Position.X : visible.End.X, visible.Position.Y + visible.Size.Y * (0.15f + 0.6f * Random.Shared.NextSingle()));
            int count = 3 + Random.Shared.Next(5);
            for (int i = 0; i < count; i++)
            {
                // A wedge behind the first one
                var behind = new Vector2((i + 1) / 2 * (isEastward ? -11 : 11), (i + 1) / 2 * (i % 2 == 0 ? 8 : -8));
                Animal bird = AddAnimal(Critter.Bird, start + behind, 46);
                bird.Goal = new Vector2(isEastward ? 1 : -1, 0.12f);
                bird.Sprite.FlipH = !isEastward;
                _birds.Add(bird);
            }
        }
        foreach (Animal bird in _birds)
        {
            bird.Place += bird.Goal * bird.Pace * (float)delta;
            bird.Sprite.Position = bird.Place.Round();
            bird.Sprite.Scale = new Vector2(1, MathF.Sin(_time * 9 + bird.Phase) > 0 ? 1 : -0.6f);
        }
    }

    private static Texture2D GetPicture(Critter kind, int variant)
    {
        if (Pictures.TryGetValue((kind, variant), out Texture2D? known)) return known;
        return Pictures[(kind, variant)] = kind switch
        {
            Critter.Sheep => Paint("efe9dc", "c9c0ae", "33222a",
                "..ooooo...",
                ".oAAAAAoo.",
                "oAAAAAAooo",
                "oAAAABAooo",
                ".oBBBBBoo.",
                "..ooooo...",
                "..o...o..."),
            Critter.Chicken => Paint(variant == 1 ? "b0622f" : variant == 2 ? "5a4a48" : "f4efe2", variant == 1 ? "8a4722" : variant == 2 ? "3f3433" : "d2c8b2", "c8402f",
                "....CC.",
                "o..oAA.",
                "oAoAAoy",
                "oAAABA.",
                ".oBBB..",
                "..y.y.."),
            Critter.Deer => Paint("a9713f", "835431", "e9dcc0",
                variant == 0 ? "........o.o.o" : ".............",
                variant == 0 ? "........oo.oo" : ".........o.o.",
                "..........AA.",
                ".........oAoA",
                "..ooooooAAAo.",
                ".CAAAAAAAAo..",
                ".oAABAABAAo..",
                "..BBBCCBBo...",
                "..o.o..o.o...",
                "..o.o..o.o...",
                "..o.o..o.o..."),
            Critter.Rabbit => Paint(variant == 1 ? "b9b3ab" : "a07c55", variant == 1 ? "8f8982" : "7c5d3e", "f4efe2",
                "....o.o",
                "....AoA",
                ".ooAAAo",
                "CAAABA.",
                ".BB.BB."),
            Critter.Duck => Paint(variant == 1 ? "f4efe2" : "8a6a48", variant == 1 ? "d2c8b2" : "674c33", variant == 1 ? "f4efe2" : "3f7a4a",
                "....CC..",
                "o...CoCy",
                "AoooAC..",
                "oAAAAA..",
                ".BBBB...",
                "w.www.w."),
            Critter.Butterfly => Paint(variant == 1 ? "f2c53d" : variant == 2 ? "f4efe2" : "7d8fe0", "33222a", "ffffff",
                "A...A",
                "AAoAA",
                ".AoA.",
                "AAoAA"),
            _ => Paint("3a3440", "3a3440", "3a3440",
                "A.......A",
                ".AA...AA.",
                "...AAA...",
                "....A...."),
        };
    }

    private static ImageTexture Paint(string first, string second, string third, params string[] rows)
    {
        Image image = Image.CreateEmpty(rows[0].Length, rows.Length, false, Image.Format.Rgba8);
        for (int y = 0; y < rows.Length; y++)
        {
            for (int x = 0; x < rows[y].Length; x++)
            {
                Color? color = rows[y][x] switch
                {
                    'A' => Color.FromHtml(first),
                    'B' => Color.FromHtml(second),
                    'C' => Color.FromHtml(third),
                    'o' => Palettes.Outline,
                    'y' => Color.FromHtml("e9a13b"),
                    'w' => new Color(1, 1, 1, 0.5f),
                    _ => null,
                };
                if (color is { } tone) image.SetPixel(x, y, tone);
            }
        }
        return ImageTexture.CreateFromImage(image);
    }
}
