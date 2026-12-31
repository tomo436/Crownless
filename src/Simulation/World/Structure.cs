using Crownless.Simulation.Economy;

namespace Crownless.Simulation.World;

// The order is stored in save games. Add new species only at the end.
public enum StructureKind : byte
{
    Campfire,
    Hut,
    LeaderHouse,
    Storage,
    Farmhouse,
    HunterLodge,
    Workshop,
    CharcoalKiln,
    Bakery,
    Woodcutter,
    Quarry,
    Mine,
    Smithy,
    Barracks,
    TradingPost,
    Well,
    Healer,
    Townhouse,
    Pasture,
    Weaver,
    Chapel,
    Watchtower,
    Wall,
}

public enum WorkPriority : byte
{
    Off,
    Low,
    Normal,
    High,
}

public enum FieldState : byte
{
    Fallow,
    Sown,
    Ripe,
}

/// <summary>A building or construction site on the map.</summary>
public sealed class Structure
{
    /// <summary>All buildings occupy 2 by 2 tiles.</summary>
    public const int Size = 2;

    private const int FieldColumns = 4;
    private const int FieldRows = 3;

    internal Structure(int id, StructureKind kind, TilePos position, bool isBuilt = true)
    {
        Id = id;
        Kind = kind;
        Position = position;
        Product = Recipe.ProductsOf(kind).Cast<Resource?>().FirstOrDefault();
        WorkDone = isBuilt ? Info.BuildWork : 0;
        FieldTiles = GetFootprint(kind).Fields.Select(t => new TilePos(position.X + t.X, position.Y + t.Y)).ToList();
        Fields = new FieldState[FieldTiles.Count];
    }

    public int Id { get; }
    public StructureKind Kind { get; }

    /// <summary>Top left tile.</summary>
    public TilePos Position { get; }

    public StructureInfo Info => StructureInfo.Get(Kind);

    public WorkPriority Priority { get; internal set; } = WorkPriority.Normal;

    /// <summary>What is produced here, only for buildings with a choice.</summary>
    public Resource? Product { get; internal set; }

    public int WorkDone { get; internal set; }
    public bool IsBuilt => WorkDone >= Info.BuildWork;
    public float BuildProgress => WorkDone / (float)Info.BuildWork;

    /// <summary>Strength of the fire from 0 (none) to 100.</summary>
    public float Fire { get; internal set; }

    public bool IsBurning => Fire > 0;

    /// <summary>Share of the building the fire has already eaten, from 0 to 1.</summary>
    public float Damage { get; internal set; }

    /// <summary>Fields to the right of a farm, otherwise empty.</summary>
    public IReadOnlyList<TilePos> FieldTiles { get; }

    /// <summary>State of the fields in the order of <see cref="FieldTiles"/>.</summary>
    internal FieldState[] Fields { get; }

    public IEnumerable<TilePos> Tiles => Area(0);

    public IEnumerable<TilePos> SurroundingTiles => Area(1).Except(Tiles);

    /// <summary>Tiles from which the building is used: around the fire and walls, otherwise in front of the door.</summary>
    public IEnumerable<TilePos> AccessTiles => Kind is StructureKind.Campfire or StructureKind.Wall
        ? SurroundingTiles
        : [new(Position.X, Position.Y + Size), new(Position.X + 1, Position.Y + Size)];

    /// <summary>Occupied tiles and fields of a building type, relative to the top left tile.</summary>
    public static (IEnumerable<TilePos> Tiles, IEnumerable<TilePos> Fields) GetFootprint(StructureKind kind) => (
        Rectangle(0, Size, Size),
        kind == StructureKind.Farmhouse ? Rectangle(Size, FieldColumns, FieldRows) : []);

    public FieldState GetField(int index) => Fields[index];

    /// <summary>Distance in tiles, directly adjacent is 1.</summary>
    public int DistanceTo(TilePos tile)
    {
        int dx = Math.Max(Math.Max(Position.X - tile.X, tile.X - (Position.X + Size - 1)), 0);
        int dy = Math.Max(Math.Max(Position.Y - tile.Y, tile.Y - (Position.Y + Size - 1)), 0);
        return Math.Max(dx, dy);
    }

    private IEnumerable<TilePos> Area(int margin)
    {
        for (int y = -margin; y < Size + margin; y++)
        {
            for (int x = -margin; x < Size + margin; x++) yield return new TilePos(Position.X + x, Position.Y + y);
        }
    }

    private static IEnumerable<TilePos> Rectangle(int left, int width, int height) =>
        from y in Enumerable.Range(0, height)
        from x in Enumerable.Range(left, width)
        select new TilePos(x, y);
}
