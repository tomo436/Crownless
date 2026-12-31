namespace Crownless.Simulation.World;

/// <summary>Simple random noise. The same seed always gives the same values.</summary>
internal static class Noise
{
    /// <summary>Random value from 0 up to but not including 1 for exactly one tile.</summary>
    public static float Hash(int x, int y, int seed)
    {
        unchecked
        {
            uint h = (uint)seed * 0x9E3779B1u;
            h = (h ^ (uint)x) * 0x85EBCA6Bu;
            h ^= h >> 13;
            h = (h ^ (uint)y) * 0xC2B2AE35u;
            h ^= h >> 16;
            h *= 0x27D4EB2Fu;
            h ^= h >> 15;
            return (h >> 8) / 16777216f;
        }
    }

    /// <summary>Smooth noise from 0 to 1 made of several layers, from coarse to fine.</summary>
    public static float Fractal(float x, float y, int seed, int octaves)
    {
        float sum = 0f, amplitude = 1f, total = 0f;
        for (int i = 0; i < octaves; i++)
        {
            sum += Smooth(x, y, unchecked(seed + i * 1013)) * amplitude;
            total += amplitude;
            amplitude *= 0.5f;
            x *= 2f;
            y *= 2f;
        }
        return sum / total;
    }

    private static float Smooth(float x, float y, int seed)
    {
        int x0 = (int)MathF.Floor(x), y0 = (int)MathF.Floor(y);
        float tx = Fade(x - x0), ty = Fade(y - y0);
        float top = Lerp(Hash(x0, y0, seed), Hash(x0 + 1, y0, seed), tx);
        float bottom = Lerp(Hash(x0, y0 + 1, seed), Hash(x0 + 1, y0 + 1, seed), tx);
        return Lerp(top, bottom, ty);
    }

    private static float Fade(float t) => t * t * (3f - 2f * t);

    private static float Lerp(float a, float b, float t) => a + (b - a) * t;
}
