using Crownless.Simulation.Economy;
using Crownless.Simulation.People;

namespace Crownless.Simulation.Trade;

/// <summary>A possible exchange of goods for gold.</summary>
/// <param name="Amount">0 if there is nothing to exchange.</param>
public readonly record struct Deal(Resource Resource, int Amount, int Price);

/// <summary>A travelling merchant who trades goods by the campfire.</summary>
public sealed class Merchant
{
    /// <summary>Everything the merchant buys and sells.</summary>
    public static IReadOnlyList<Resource> Wares { get; } = Enum.GetValues<Resource>().Where(r => r != Resource.Gold).ToArray();

    public required Resident Person { get; init; }

    /// <summary>The merchant's goods and gold.</summary>
    public Stock Stock { get; } = new();

    /// <summary>The merchant moves on from this tick. Applies only after arrival.</summary>
    public long LeavesTick { get; internal set; }

    /// <summary>Stands by the fire and trades.</summary>
    public bool IsTrading { get; internal set; }

    public bool IsLeaving { get; internal set; }

    public int Id => Person.Id;
}
