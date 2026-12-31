namespace Crownless.Simulation.Combat;

/// <summary>Everything the village fights against: wild animals and bandits.</summary>
public abstract class Enemy : Creature
{
    /// <summary>Gives up and is no longer a danger.</summary>
    public abstract bool IsLeaving { get; }

    /// <summary>Is currently a danger to flee from or defend against.</summary>
    public abstract bool IsHunting { get; }

    /// <summary>Reference value for residents weighing up whether to fight. A brave one counts as 1.</summary>
    internal abstract float Strength { get; }
}
