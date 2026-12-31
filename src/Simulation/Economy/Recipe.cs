using Crownless.Simulation.World;

namespace Crownless.Simulation.Economy;

/// <summary>Processing of a raw material in a building.</summary>
/// <param name="Input">Fetched from storage by the worker.</param>
/// <param name="Coal">Additional fuel, taken from the supplies only during production.</param>
public sealed record Recipe(Goods Input, Goods Output, int Ticks, int Coal = 0)
{
    private static readonly Recipe Charcoal = new(new(Resource.Wood, 2), new(Resource.Coal, 4), 150);
    private static readonly Recipe Bread = new(new(Resource.Grain, 4), new(Resource.Bread, 8), 80);

    private static readonly Recipe Weaving = new(new(Resource.Wool, 2), new(Resource.Clothes, 1), 220);

    private static readonly Recipe[] Smithing =
    [
        new(new(Resource.Iron, 1), new(Resource.Tools, 1), 200, Coal: 1),
        new(new(Resource.Iron, 2), new(Resource.Swords, 1), 300, Coal: 2),
        new(new(Resource.Wood, 4), new(Resource.Bows, 1), 250),
    ];

    /// <summary>Goods to choose from in this building.</summary>
    public static IEnumerable<Resource> ProductsOf(StructureKind kind) =>
        kind == StructureKind.Smithy ? Smithing.Select(r => r.Output.Resource) : [];

    public static Recipe? For(Structure structure) => structure.Kind switch
    {
        StructureKind.CharcoalKiln => Charcoal,
        StructureKind.Bakery => Bread,
        StructureKind.Weaver => Weaving,
        StructureKind.Smithy => Array.Find(Smithing, r => r.Output.Resource == structure.Product),
        _ => null,
    };
}
