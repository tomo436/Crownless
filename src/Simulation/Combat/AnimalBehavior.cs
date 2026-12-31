using Crownless.Simulation.People;
using Crownless.Simulation.Recruiting;
using Crownless.Simulation.Time;
using Crownless.Simulation.World;

namespace Crownless.Simulation.Combat;

/// <summary>Makes wolves and bears appear, roam, hunt and disappear again.</summary>
internal static class AnimalBehavior
{
    // Wolves come only in winter, and only one pack at a time.
    private const int WolvesPercentPerDay = 35;
    private const int MinPack = 2;
    private const int MaxPack = 8;
    private const int ResidentsPerExtraWolf = 10;
    private const int WolfDays = 2;

    // No bear shows up in the first spring.
    private const int BearPercentPerDay = 12;
    private const int MinBearDistance = 24;
    private const int MaxBearDistance = 44;
    private const int BearDistanceToHouses = 16;

    // Distances from the village square in tiles.
    private const int MinArrival = 28;
    private const int MaxArrival = 36;
    private const int ArrivalDistanceToPeople = 15;
    private const int MinProwl = 10;
    private const int MaxProwl = 18;

    private const int BearRoam = 5;
    private const int BearTerritory = 10;
    private const int LosesSightAfter = 5;
    private const int PlaceAttempts = 80;

    /// <summary>Once a day: an animal may appear.</summary>
    public static void StartDay(GameState game)
    {
        if (game.Date.Season == Season.Winter)
        {
            if (game.Animals.All(a => a.Kind != AnimalKind.Wolf) && game.Random.Next(100) < WolvesPercentPerDay) SpawnPack(game);
        }
        else if (game.Date.Tick >= GameDate.TicksPerSeason
            && game.Animals.All(a => a.Kind != AnimalKind.Bear)
            && game.Random.Next(100) < BearPercentPerDay)
        {
            SpawnBear(game);
        }
    }

    public static void Advance(GameState game, Animal animal)
    {
        if (!animal.IsLeaving && game.Date.Tick >= animal.LeavesTick) Leave(game, animal);
        if (!animal.IsLeaving && FindTarget(game, animal) is { } target)
        {
            animal.TargetId = target.Id;
            if (Fighting.Pursue(game, animal, target, AnimalInfo.Get(animal.Kind).Attack)) return;
        }
        animal.TargetId = 0;
        Roam(game, animal);
    }

    /// <summary>Disappears as soon as it is far enough from the village.</summary>
    public static void Leave(GameState game, Animal animal)
    {
        if (animal.IsLeaving) return;
        animal.HasGivenUp = true;
        animal.TargetId = 0;
        animal.WaitTicks = 0;
        // Without a way out it simply disappears.
        if (StrangerBehavior.FindPlace(game, MinArrival, MaxArrival) is not { } exit
            || !Movement.TryRedirect(game, animal, [exit])) game.RemoveAnimal(animal);
    }

    private static void SpawnPack(GameState game)
    {
        // Never right next to someone, or there would be no escape. If there are people everywhere, no pack comes today.
        if (StrangerBehavior.FindPlace(game, MinArrival, MaxArrival) is not { } entry
            || game.Residents.Any(r => Fighting.Distance(r.Tile, entry) < ArrivalDistanceToPeople)) return;

        int size = MinPack + (int)(game.Date.Year - 1) + game.Residents.Count / ResidentsPerExtraWolf;
        size = Math.Min(size, MaxPack);
        List<TilePos> places = Around(entry, 2).Where(t => IsReachable(game, t)).Take(size).ToList();
        foreach (TilePos place in places)
        {
            game.AddAnimal(new Animal(AnimalKind.Wolf)
            {
                Id = game.NextAnimalId++,
                Tile = place,
                Home = entry,
                LeavesTick = game.Date.Tick + WolfDays * GameDate.TicksPerDay,
            });
        }
        game.AddNews(new AnimalsArrived(AnimalKind.Wolf, places.Count));
    }

    private static void SpawnBear(GameState game)
    {
        for (int i = 0; i < PlaceAttempts; i++)
        {
            if (StrangerBehavior.FindPlace(game, MinBearDistance, MaxBearDistance) is not { } den) continue;
            if (game.Map.GetTerrain(den.X, den.Y) != Terrain.ForestFloor) continue;
            if (game.Map.Structures.Any(s => s.DistanceTo(den) < BearDistanceToHouses)) continue;

            long winter = (game.Date.Year - 1) * GameDate.TicksPerYear + (int)Season.Winter * GameDate.TicksPerSeason;
            game.AddAnimal(new Animal(AnimalKind.Bear) { Id = game.NextAnimalId++, Tile = den, Home = den, LeavesTick = winter });
            game.AddNews(new AnimalsArrived(AnimalKind.Bear, 1));
            return;
        }
    }

    /// <summary>Sticks to its current victim while in sight, otherwise picks the nearest.</summary>
    private static Resident? FindTarget(GameState game, Animal animal)
    {
        int sight = AnimalInfo.Get(animal.Kind).Sight;
        Resident? best = null;
        int bestDistance = int.MaxValue;
        foreach (Resident resident in game.Residents)
        {
            int distance = Fighting.Distance(resident.Tile, animal.Tile);
            bool isCurrent = resident.Id == animal.TargetId;
            if (distance > sight + (isCurrent ? LosesSightAfter : 0) || resident.Health <= 0 || resident.IsTravelling || resident.IsChild) continue;
            if (animal.Kind == AnimalKind.Bear && Fighting.Distance(resident.Tile, animal.Home) > BearTerritory) continue;
            if (distance >= bestDistance && !isCurrent) continue;
            if (Fighting.IsProtected(game, resident.Tile)) continue;
            best = resident;
            bestDistance = isCurrent ? -1 : distance;
        }
        return best;
    }

    private static void Roam(GameState game, Animal animal)
    {
        if (animal.NextTile is not null)
        {
            if (Movement.Advance(animal) && animal.NextTile is not null) Movement.BeginStep(game.Map, animal);
            return;
        }
        if (animal.IsLeaving)
        {
            game.RemoveAnimal(animal);
            return;
        }
        if (animal.WaitTicks > 0)
        {
            animal.WaitTicks--;
            return;
        }

        TilePos? place = animal.Kind == AnimalKind.Wolf
            ? StrangerBehavior.FindPlace(game, MinProwl, MaxProwl)
            : new TilePos(animal.Home.X + game.Random.Next(-BearRoam, BearRoam + 1), animal.Home.Y + game.Random.Next(-BearRoam, BearRoam + 1));
        if (place is { } tile && IsReachable(game, tile)) Movement.TryStart(game, animal, [tile]);
        if (animal.NextTile is null || animal.Kind == AnimalKind.Bear) animal.WaitTicks = game.Random.Next(20, 80);
    }

    private static bool IsReachable(GameState game, TilePos tile) => game.Map.IsWalkable(tile) && game.IsOnMainland(tile);

    private static IEnumerable<TilePos> Around(TilePos center, int radius) =>
        from y in Enumerable.Range(center.Y - radius, 2 * radius + 1)
        from x in Enumerable.Range(center.X - radius, 2 * radius + 1)
        select new TilePos(x, y);
}
