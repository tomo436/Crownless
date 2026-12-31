namespace Crownless.Simulation.World;

/// <summary>Fixed properties of a building type. All numbers are starting values open to balancing.</summary>
/// <param name="WoodCost">Wood paid when placing it. Together with stone it also determines the construction time.</param>
/// <param name="WorkSlots">Number of jobs.</param>
/// <param name="Housing">Number of housing places.</param>
/// <param name="StoneCost">Stone paid when placing it.</param>
/// <param name="Mines">Deposit that has to be nearby and is mined here.</param>
/// <param name="SoldierPlaces">Number of soldiers who can serve here.</param>
public sealed record StructureInfo(int WoodCost, int WorkSlots = 0, int Housing = 0, bool CanBuild = true, int StoneCost = 0, Deposit Mines = Deposit.None,
    int SoldierPlaces = 0)
{
    private const int WorkPerMaterial = 40;

    /// <summary>A deposit has to be this close to a quarry or mine.</summary>
    public const int MiningRange = 6;

    private static readonly Dictionary<StructureKind, StructureInfo> All = new()
    {
        [StructureKind.Campfire] = new(5, CanBuild: false),
        [StructureKind.Hut] = new(10, Housing: 4),
        [StructureKind.LeaderHouse] = new(15, Housing: 2, CanBuild: false),
        [StructureKind.Storage] = new(15),
        [StructureKind.Farmhouse] = new(15, WorkSlots: 2),
        [StructureKind.HunterLodge] = new(10, WorkSlots: 1),
        [StructureKind.Workshop] = new(10, WorkSlots: 2),
        [StructureKind.CharcoalKiln] = new(5, WorkSlots: 1),
        [StructureKind.Bakery] = new(15, WorkSlots: 1),
        [StructureKind.Woodcutter] = new(5, WorkSlots: 2),
        [StructureKind.Quarry] = new(10, WorkSlots: 2, Mines: Deposit.Stone),
        [StructureKind.Mine] = new(20, WorkSlots: 2, Mines: Deposit.Iron),
        [StructureKind.Smithy] = new(15, WorkSlots: 1, StoneCost: 10),
        [StructureKind.Barracks] = new(20, StoneCost: 15, SoldierPlaces: 4),
        [StructureKind.TradingPost] = new(25),
        [StructureKind.Well] = new(20),
        [StructureKind.Healer] = new(20, WorkSlots: 1),
        [StructureKind.Townhouse] = new(15, Housing: 8, StoneCost: 20),
        [StructureKind.Pasture] = new(15, WorkSlots: 1),
        [StructureKind.Weaver] = new(15, WorkSlots: 1, StoneCost: 5),
        [StructureKind.Chapel] = new(20, StoneCost: 30),
        [StructureKind.Watchtower] = new(10, StoneCost: 20),
        [StructureKind.Wall] = new(0, StoneCost: 4),
    };

    /// <summary>Gold can also be mined in a mine.</summary>
    internal bool CanMine(Deposit deposit) => deposit != Deposit.None && (deposit == Mines || (Mines == Deposit.Iron && deposit == Deposit.Gold));

    /// <summary>Work needed for completion. A helper without a builder's hut manages one point per tick.</summary>
    public int BuildWork => (WoodCost + StoneCost) * WorkPerMaterial;

    public static StructureInfo Get(StructureKind kind) => All[kind];
}
