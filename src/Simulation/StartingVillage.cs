using Crownless.Simulation.Economy;
using Crownless.Simulation.People;
using Crownless.Simulation.Time;
using Crownless.Simulation.World;

namespace Crownless.Simulation;

/// <summary>
/// Founds the village at the start: roads, the most important buildings, supplies and the first four residents.
/// Everything for food and coal is built by the player.
/// </summary>
internal static class StartingVillage
{
    // The bread lasts four people about 22 days, the wood is enough for the first workplaces.
    private const int StartingBread = 60;
    internal const int StartingWood = 50;

    /// <summary>Hardly any tree grows there.</summary>
    internal const int StartingWoodInDesert = 120;

    /// <summary>Where fields yield less, the first year is harder.</summary>
    internal const int ExtraBreadOnPoorSoil = 20;
    private const int Followers = 3;
    internal const int VillagerLooks = 64;
    private const int AdministrationSalt = 4711;

    private static readonly (StructureKind Kind, int X, int Y)[] Layout =
    [
        (StructureKind.Campfire, -1, -1),
        (StructureKind.Hut, -8, -2),
        (StructureKind.LeaderHouse, -5, -2),
        (StructureKind.Storage, 3, -2),
        (StructureKind.Workshop, -5, 2),
    ];

    public static void Found(GameState game)
    {
        WorldMap map = game.Map;
        for (int x = -8; x <= 7; x++) map.SetTerrain(map.Start.X + x, map.Start.Y, Terrain.Path);
        for (int y = -2; y <= 1; y++)
        {
            for (int x = -2; x <= 1; x++) map.SetTerrain(map.Start.X + x, map.Start.Y + y, Terrain.Path);
        }
        foreach ((StructureKind kind, int x, int y) in Layout)
        {
            map.AddStructure(new Structure(game.NextStructureId++, kind, new TilePos(map.Start.X + x, map.Start.Y + y)));
        }

        game.Stock[Resource.Bread] = StartingBread + (game.Climate == Biome.Grassland ? 0 : ExtraBreadOnPoorSoil);
        game.Stock[Resource.Wood] = game.Climate == Biome.Desert ? StartingWoodInDesert : StartingWood;
        for (int i = 0; i <= Followers; i++)
        {
            AddResident(game, new TilePos(map.Start.X - 2 + i, map.Start.Y + 2), isLeader: i == 0);
        }
    }

    public static Resident AddResident(GameState game, TilePos tile, bool isLeader = false)
    {
        Resident resident = CreatePerson(game, tile, isLeader);
        game.AddResident(resident);
        return resident;
    }

    /// <summary>Invents a random person who does not belong to anyone yet.</summary>
    public static Resident CreatePerson(GameState game, TilePos tile, bool isLeader = false)
    {
        if (!game.Map.IsWalkable(tile)) throw new ArgumentException($"Nobody can stand on {tile}.", nameof(tile));

        GameRandom random = game.Random;
        int id = game.NextResidentId++, age = random.Next(18, 41);
        Trait[] traits = Enum.GetValues<Trait>();
        random.Shuffle(traits);
        bool isFemale = random.Next(2) == 0;

        return new Resident
        {
            Id = id,
            Name = ResidentNames.Pick(random, isFemale, game.People.Select(p => p.Name)),
            IsFemale = isFemale,
            IsLeader = isLeader,
            IsOfRulingFamily = isLeader,
            Look = random.Next(VillagerLooks),
            BornTick = game.Date.Tick - (long)age * GameDate.TicksPerYear / Resident.LifeYearsPerYear,
            Charisma = random.Next(isLeader ? 5 : 2, 9),
            Traits = traits[..random.Next(1, 3)],
            Leadership = random.Next(isLeader ? 5 : 2, 9),
            Administration = (isLeader ? 5 : 2) + (int)(Noise.Hash(id, game.Map.Seed, AdministrationSalt) * (isLeader ? 4 : 7)),
            Tile = tile,
        };
    }
}
