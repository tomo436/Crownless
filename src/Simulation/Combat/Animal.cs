using Crownless.Simulation.World;

namespace Crownless.Simulation.Combat;

// The order is stored in save games. Add new species only at the end.
public enum AnimalKind : byte
{
    /// <summary>Comes in packs in winter, looking for prey.</summary>
    Wolf,
    /// <summary>Lives alone in the forest and defends its territory.</summary>
    Bear,
}

/// <summary>A dangerous animal. The game that hunters pursue does not count.</summary>
public sealed class Animal : Enemy
{
    internal Animal(AnimalKind kind)
    {
        Kind = kind;
        Health = MaxHealth;
    }

    public AnimalKind Kind { get; }
    public override float MaxHealth => AnimalInfo.Get(Kind).MaxHealth;

    /// <summary>A bear roams around this tile.</summary>
    public TilePos Home { get; init; }

    /// <summary>It moves on from this tick.</summary>
    public long LeavesTick { get; init; }

    internal bool HasGivenUp { get; set; }

    public override bool IsLeaving => HasGivenUp;

    /// <summary>Is currently after someone.</summary>
    public override bool IsHunting => TargetId != 0 && !IsLeaving;

    internal override float Strength => AnimalInfo.Get(Kind).Strength;
    internal override float Pace => AnimalInfo.Get(Kind).Pace;
}

/// <summary>Fixed values of a species, all open to balancing.</summary>
/// <param name="Strength">Reference value for residents weighing up whether to fight. A brave one counts as 1.</param>
/// <param name="Sight">Distance at which it attacks people.</param>
/// <param name="Meat">Meat for whoever kills it.</param>
/// <param name="FleesBelow">Share of its health below which it gives up.</param>
internal sealed record AnimalInfo(float MaxHealth, Attack Attack, float Strength, int Sight, float Pace, int Meat, float FleesBelow)
{
    private static readonly AnimalInfo Wolf = new(40, new Attack(1, 6, 11, 18), Strength: 1, Sight: 8, Pace: 0.8f, Meat: 3, FleesBelow: 0.35f);
    private static readonly AnimalInfo Bear = new(130, new Attack(1, 12, 20, 25), Strength: 4, Sight: 3, Pace: 0.95f, Meat: 12, FleesBelow: 0.15f);

    public static AnimalInfo Get(AnimalKind kind) => kind == AnimalKind.Wolf ? Wolf : Bear;
}
