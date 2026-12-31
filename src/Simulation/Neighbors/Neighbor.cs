using Crownless.Simulation.Combat;
using Crownless.Simulation.Economy;
using Crownless.Simulation.Realms;
using Crownless.Simulation.Trade;
using Crownless.Simulation.World;

namespace Crownless.Simulation.Neighbors;

/// <summary>What the leader saw on the last visit.</summary>
/// <param name="Stock">Supplies on that day, from which the prices follow.</param>
public sealed record Visit(long Tick, int Residents, Stock Stock);

/// <summary>A neighbouring village. Its people are only counted and not simulated individually.</summary>
public sealed class Neighbor
{
    /// <summary>How far the village reaches from its centre. The player cannot build here.</summary>
    public const int Radius = 13;

    public const int ResidentsPerHouse = 5;
    public const int MaxResidents = 60;

    /// <summary>The two roads run this far to the right of and below the centre.</summary>
    public const int StreetOffset = 3;
    public const int StreetReach = 10;

    internal const float StartingRelation = 50f;
    private const float MaxRelation = 100f;
    private const int HungryAfterDays = 3;

    /// <summary>One in four residents fights when the village is attacked.</summary>
    internal const int ResidentsPerFighter = 4;

    /// <summary>Below this the village no longer trades with you and only accepts gifts.</summary>
    private const float HostileBelow = 15f;

    public required int Id { get; init; }
    public required string Name { get; init; }
    public required Biome Biome { get; init; }

    /// <summary>Top left tile of the village fire.</summary>
    public required TilePos Center { get; init; }

    /// <summary>All building plots, the nearest first.</summary>
    public required IReadOnlyList<TilePos> Plots { get; init; }

    public int HouseCount { get; internal set; }

    /// <summary>Top left tiles of the houses. Abandoned ones remain as ruins.</summary>
    public IEnumerable<TilePos> Houses => Plots.Take(HouseCount);

    public int InhabitedHouses => Math.Min(HouseCount, (Residents + ResidentsPerHouse - 1) / ResidentsPerHouse);

    public int Residents { get; internal set; }

    /// <summary>Residents at the start of this year.</summary>
    public int ResidentsAtNewYear { get; internal set; }

    public bool IsAbandoned => Residents == 0;

    public Stock Stock { get; } = new();

    /// <summary>Mood from 0 to 100. Only content villages grow.</summary>
    public float Mood { get; internal set; } = 60f;

    /// <summary>How good this year's harvest will be, 1 is an ordinary year.</summary>
    internal float Harvest { get; set; } = 1f;

    internal int HungryDays { get; set; }

    /// <summary>Duration of the journey from the player's village, 0 until someone has measured it. Not stored in the save game.</summary>
    internal int TravelTicks { get; set; }

    public bool IsHungry => HungryDays >= HungryAfterDays;

    /// <summary>When bandits last raided the village, or null.</summary>
    public long? LastRaidTick { get; internal set; }

    public Visit? LastVisit { get; internal set; }

    /// <summary>How the village feels about you, from 0 to 100. Trade and gifts improve it.</summary>
    public float Relation { get; internal set; } = StartingRelation;

    /// <summary>A vassal trades with you even if it does not like you.</summary>
    public bool IsHostile => Vassalage is null && Relation < HostileBelow;

    /// <summary>Exists only while the village is your vassal.</summary>
    public Vassalage? Vassalage { get; internal set; }

    /// <summary>Exists only while the village is the vassal of another neighbouring village.</summary>
    public Fealty? Fealty { get; internal set; }

    /// <summary>Exists only while the village or the kingdom it rules is allied with you.</summary>
    public Alliance? Alliance { get; internal set; }

    /// <summary>Before this they do not talk about submission or an alliance again.</summary>
    public long NextTalkTick { get; internal set; }

    /// <summary>The battle going on here or waiting for your decision, or null.</summary>
    public Battle? Battle { get; internal set; }

    /// <summary>Defenders still recovering from a battle.</summary>
    public int WoundedFighters { get; internal set; }

    /// <summary>Fighters currently away with an army. Derived from the army when loading.</summary>
    public int AwayFighters { get; internal set; }

    /// <summary>Number of people who would defend the village today.</summary>
    public int Fighters => Math.Max(0, Residents / ResidentsPerFighter - WoundedFighters - AwayFighters);

    public bool Contains(TilePos tile) => DistanceTo(tile) <= Radius;

    /// <summary>Distance from the village fire in tiles.</summary>
    internal int DistanceTo(TilePos tile)
    {
        int dx = Math.Max(Math.Max(Center.X - tile.X, tile.X - (Center.X + Structure.Size - 1)), 0);
        int dy = Math.Max(Math.Max(Center.Y - tile.Y, tile.Y - (Center.Y + Structure.Size - 1)), 0);
        return Math.Max(dx, dy);
    }

    /// <summary>Tiles around the village fire.</summary>
    internal IEnumerable<TilePos> Square
    {
        get
        {
            for (int y = -1; y <= Structure.Size; y++)
            {
                for (int x = -1; x <= Structure.Size; x++)
                {
                    var tile = new TilePos(Center.X + x, Center.Y + y);
                    if (DistanceTo(tile) == 1) yield return tile;
                }
            }
        }
    }

    /// <summary>What the village usually sells and what it lacks.</summary>
    public (IReadOnlyList<Resource> Sells, IReadOnlyList<Resource> Needs) Wares => NeighborEconomy.GetWares(Biome);

    internal void ChangeRelation(float change) => Relation = Math.Clamp(Relation + change, 0f, MaxRelation);

    /// <summary>The village as it was on the last visit, for calculations.</summary>
    internal Neighbor? AsLastSeen()
    {
        if (LastVisit is not { } visit) return null;
        var seen = new Neighbor { Id = Id, Name = Name, Biome = Biome, Center = Center, Plots = Plots, HouseCount = HouseCount, Residents = visit.Residents };
        foreach (Goods goods in visit.Stock.Contents) seen.Stock.Add(goods);
        return seen;
    }

    /// <summary>What an amount cost on the last visit.</summary>
    public static Deal GetPurchase(Visit visit, Resource resource, float reputation)
    {
        int stock = visit.Stock[resource], amount = Math.Min(Prices.GetLot(resource), stock);
        return new Deal(resource, amount, Prices.ToBuy(resource, amount, stock, NeighborEconomy.GetUsualStock(resource, visit.Residents), reputation));
    }

    /// <summary>What an amount would have earned on the last visit.</summary>
    public static Deal GetSale(Visit visit, Resource resource, float reputation)
    {
        int amount = Prices.GetLot(resource);
        return new Deal(resource, amount, Prices.ToSell(resource, amount, visit.Stock[resource], NeighborEconomy.GetUsualStock(resource, visit.Residents), reputation));
    }
}
