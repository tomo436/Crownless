namespace Crownless.Simulation.World;

public readonly record struct TilePos(int X, int Y);

/// <summary>The game world as a grid. Knows no presentation and no Godot types.</summary>
public sealed class WorldMap
{
    // Duration of a straight step in ticks.
    internal const byte PathStep = 4;
    private const byte GrassStep = 5;
    private const byte RoughStep = 6;
    private const byte ObstacleStep = 12;

    private readonly Terrain[] _terrain;
    private readonly Biome[] _biomes;
    private readonly bool[] _trees;
    private readonly Deposit[] _deposits;
    private readonly bool[] _occupied;
    private readonly byte[] _stepTicks;
    private readonly List<Structure> _structures = [];
    private List<TilePos> _changedTiles = [];

    public WorldMap(int width, int height, int seed)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        Width = width;
        Height = height;
        Seed = seed;
        _terrain = new Terrain[width * height];
        _biomes = new Biome[width * height];
        _trees = new bool[width * height];
        _deposits = new Deposit[width * height];
        _occupied = new bool[width * height];
        _stepTicks = new byte[width * height];
        for (int i = 0; i < _stepTicks.Length; i++) UpdateStep(i);
    }

    public int Width { get; }
    public int Height { get; }
    public int Seed { get; }

    /// <summary>Centre of the free area where the player starts.</summary>
    public TilePos Start { get; internal set; }

    public IReadOnlyList<Structure> Structures => _structures;

    public bool Contains(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;

    public bool Contains(TilePos tile) => Contains(tile.X, tile.Y);

    public Terrain GetTerrain(int x, int y) => _terrain[Index(x, y)];

    public Biome GetBiome(TilePos tile) => _biomes[Index(tile.X, tile.Y)];

    public bool HasTree(int x, int y) => _trees[Index(x, y)];

    public Deposit GetDeposit(TilePos tile) => _deposits[Index(tile.X, tile.Y)];

    /// <summary>Water, rock faces and buildings block the way. Forest can be crossed slowly.</summary>
    public bool IsWalkable(int x, int y) => GetStepTicks(x, y) > 0;

    /// <summary>Ticks for a straight step onto this tile, or 0 if it is blocked. Precomputed for pathfinding.</summary>
    internal int GetStepTicks(int x, int y) => Contains(x, y) ? _stepTicks[y * Width + x] : 0;

    /// <summary>Like <see cref="GetStepTicks"/>, row by row for all tiles.</summary>
    internal ReadOnlySpan<byte> StepTicks => _stepTicks;

    public bool IsWalkable(TilePos tile) => IsWalkable(tile.X, tile.Y);

    public Structure? FindStructure(int id) => _structures.Find(s => s.Id == id);

    public Structure? FindStructureAt(TilePos tile) => _structures.Find(s => s.Tiles.Contains(tile));

    /// <summary>Returns all tiles whose ground, tree or deposit has changed since the last call.</summary>
    public IReadOnlyList<TilePos> TakeChangedTiles()
    {
        List<TilePos> changed = _changedTiles;
        if (changed.Count > 0) _changedTiles = [];
        return changed;
    }

    /// <summary>Checks only the ground. Whether the village can afford it is known by <see cref="GameState"/>.</summary>
    internal bool CanPlace(Structure structure) =>
        structure.Tiles.All(t => IsFree(t) && GetTerrain(t.X, t.Y) != Terrain.Field)
        && structure.FieldTiles.All(t => IsFree(t) && GetTerrain(t.X, t.Y).IsFertile());

    /// <summary>Like <see cref="CanPlace"/>, but for save games in which the fields already exist.</summary>
    internal bool CanRestore(Structure structure) =>
        structure.Tiles.All(IsFree)
        && structure.FieldTiles.All(t => Contains(t) && GetTerrain(t.X, t.Y) == Terrain.Field);

    internal void AddStructure(Structure structure)
    {
        SetOccupied(structure, true);
        foreach (TilePos tile in structure.FieldTiles) SetTerrain(tile.X, tile.Y, Terrain.Field);
        _structures.Add(structure);
    }

    internal void RemoveStructure(Structure structure)
    {
        if (!_structures.Remove(structure)) return;
        SetOccupied(structure, false);
        foreach (TilePos tile in structure.FieldTiles) SetTerrain(tile.X, tile.Y, Terrain.Grass);
    }

    /// <summary>The tiles of a building with this top left tile.</summary>
    internal static IEnumerable<TilePos> GetArea(TilePos corner) => Structure.GetFootprint(StructureKind.Hut).Tiles.Select(t => new TilePos(corner.X + t.X, corner.Y + t.Y));

    internal void SetOccupied(Structure structure, bool value) => SetOccupied(structure.Tiles, value);

    /// <summary>Also for houses of foreign villages, which are not part of <see cref="Structures"/>.</summary>
    internal void SetOccupied(IEnumerable<TilePos> tiles, bool value)
    {
        foreach (TilePos tile in tiles)
        {
            _occupied[Index(tile.X, tile.Y)] = value;
            UpdateStep(Index(tile.X, tile.Y));
        }
    }

    internal void SetTerrain(int x, int y, Terrain terrain)
    {
        _terrain[Index(x, y)] = terrain;
        UpdateStep(Index(x, y));
        _changedTiles.Add(new TilePos(x, y));
    }

    internal void SetBiome(TilePos tile, Biome biome)
    {
        _biomes[Index(tile.X, tile.Y)] = biome;
        UpdateStep(Index(tile.X, tile.Y));
        _changedTiles.Add(tile);
    }

    internal void SetTree(int x, int y, bool value)
    {
        if (_trees[Index(x, y)] == value) return;
        _trees[Index(x, y)] = value;
        UpdateStep(Index(x, y));
        _changedTiles.Add(new TilePos(x, y));
    }

    internal void SetDeposit(TilePos tile, Deposit value)
    {
        _deposits[Index(tile.X, tile.Y)] = value;
        UpdateStep(Index(tile.X, tile.Y));
        _changedTiles.Add(tile);
    }

    /// <summary>Marks all tiles connected to the start via allowed tiles.</summary>
    internal bool[] FindConnected(TilePos start, Func<TilePos, bool> canEnter)
    {
        var found = new bool[Width * Height];
        var open = new Stack<TilePos>([start]);
        while (open.TryPop(out TilePos tile))
        {
            if (!Contains(tile) || found[Index(tile.X, tile.Y)] || !canEnter(tile)) continue;
            found[Index(tile.X, tile.Y)] = true;
            open.Push(new(tile.X + 1, tile.Y));
            open.Push(new(tile.X - 1, tile.Y));
            open.Push(new(tile.X, tile.Y + 1));
            open.Push(new(tile.X, tile.Y - 1));
        }
        return found;
    }

    private void UpdateStep(int index)
    {
        if (_occupied[index] || _terrain[index].IsBarrier()) _stepTicks[index] = 0;
        else if (_trees[index] || _deposits[index] != Deposit.None) _stepTicks[index] = ObstacleStep;
        else _stepTicks[index] = _terrain[index] switch
        {
            Terrain.Path => PathStep,
            // Snow, scree and desert sand slow people down.
            Terrain.Grass when _biomes[index] == Biome.Grassland => GrassStep,
            _ => RoughStep,
        };
    }

    private bool IsFree(TilePos tile) => IsWalkable(tile) && !HasTree(tile.X, tile.Y) && GetDeposit(tile) == Deposit.None;

    private int Index(int x, int y) => Contains(x, y)
        ? y * Width + x
        : throw new ArgumentOutOfRangeException(nameof(x), $"Tile ({x}, {y}) lies outside the map.");
}
