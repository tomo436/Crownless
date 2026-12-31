namespace Crownless.Simulation;

/// <summary>Random numbers whose state is saved too. Loaded games therefore continue in exactly the same way.</summary>
public sealed class GameRandom(ulong state)
{
    public ulong State { get; private set; } = state;

    /// <returns>A number from 0 up to but not including <paramref name="maxExclusive"/>.</returns>
    public int Next(int maxExclusive)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxExclusive);
        unchecked
        {
            // SplitMix64
            State += 0x9E3779B97F4A7C15ul;
            ulong z = State;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9ul;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBul;
            return (int)((z ^ (z >> 31)) % (uint)maxExclusive);
        }
    }

    public int Next(int min, int maxExclusive) => min + Next(maxExclusive - min);

    public void Shuffle<T>(T[] items)
    {
        for (int i = items.Length - 1; i > 0; i--)
        {
            int other = Next(i + 1);
            (items[i], items[other]) = (items[other], items[i]);
        }
    }
}
