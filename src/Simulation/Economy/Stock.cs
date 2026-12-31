namespace Crownless.Simulation.Economy;

// The order is stored in save games. Add new resources only at the end.
public enum Resource : byte
{
    Wood,
    Coal,
    Grain,
    Bread,
    Meat,
    Stone,
    Iron,
    Tools,
    Swords,
    Bows,
    Gold,
    Salt,
    Clothes,
    Wool,
}

/// <summary>An amount of a resource, for example in a resident's hands.</summary>
public readonly record struct Goods(Resource Resource, int Amount);

/// <summary>The shared supplies of the village.</summary>
public sealed class Stock
{
    private readonly int[] _amounts = new int[Enum.GetValues<Resource>().Length];

    public int this[Resource resource]
    {
        get => _amounts[(int)resource];
        internal set => _amounts[(int)resource] = value >= 0
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), $"Not enough {resource} in stock.");
    }

    /// <summary>Ready meals. Grain has to be baked first.</summary>
    public int Food => this[Resource.Bread] + this[Resource.Meat];

    internal void Add(Goods goods) => this[goods.Resource] += goods.Amount;

    /// <summary>Everything that is in stock.</summary>
    public IReadOnlyList<Goods> Contents =>
        Enum.GetValues<Resource>().Select(r => new Goods(r, this[r])).Where(g => g.Amount > 0).ToList();

    internal bool TryTake(Goods goods)
    {
        if (this[goods.Resource] < goods.Amount) return false;
        this[goods.Resource] -= goods.Amount;
        return true;
    }

    internal bool TryTakeMeal() =>
        TryTake(new Goods(this[Resource.Meat] > this[Resource.Bread] ? Resource.Meat : Resource.Bread, 1));
}
