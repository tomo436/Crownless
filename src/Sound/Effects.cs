namespace Crownless.Sound;

public enum Effect
{
    Click,
    Place,
    Build,
    Chop,
    Pick,
    Forge,
    Arrow,
    Blades,
    Horn,
    Bell,
    Toll,
    Coins,
    Chime,
    Bird,
}

/// <summary>Short sounds, and noises that go on without a break.</summary>
public static class Effects
{
    private const double LoopOverlap = 1;

    /// <param name="variant">Every number sounds a little different, so that repeated sounds are less tiring.</param>
    public static float[] Create(Effect effect, int variant = 0)
    {
        var random = new Random((int)effect * 100 + variant);
        double tune = 1 + (random.NextDouble() - 0.5) * 0.12;
        float[] buffer;
        switch (effect)
        {
            case Effect.Click:
                buffer = Synth.CreateBuffer(0.06);
                Synth.Knock(buffer, 0, 900, 0.05, 1, random, 0.3f);
                return Synth.Normalize(buffer, 0.35f);
            case Effect.Place:
                buffer = Synth.CreateBuffer(0.3);
                Synth.Knock(buffer, 0, 130 * tune, 0.25, 1, random, 0.4f);
                Synth.Knock(buffer, 0.07, 190 * tune, 0.15, 0.6f, random, 0.5f);
                return Synth.Normalize(buffer, 0.7f);
            case Effect.Build:
                buffer = Synth.CreateBuffer(0.75);
                for (int i = 0; i < 3; i++) Synth.Knock(buffer, i * 0.22, 330 * tune, 0.12, 1 - i * 0.12f, random, 0.45f);
                return Synth.Normalize(buffer, 0.45f);
            case Effect.Chop:
                buffer = Synth.CreateBuffer(0.3);
                Synth.Knock(buffer, 0, 170 * tune, 0.22, 1, random, 0.65f);
                return Synth.Normalize(buffer, 0.5f);
            case Effect.Pick:
                buffer = Synth.CreateBuffer(0.35);
                Synth.Knock(buffer, 0, 1700 * tune, 0.16, 0.5f, random, 0.2f);
                Synth.Knock(buffer, 0, 400 * tune, 0.1, 1, random, 0.8f);
                return Synth.Normalize(buffer, 0.4f);
            case Effect.Forge:
                buffer = Synth.CreateBuffer(0.8);
                Synth.Bell(buffer, 0, 1150 * tune, 0.6, 1);
                Synth.Knock(buffer, 0, 700, 0.08, 0.8f, random, 0.6f);
                return Synth.Normalize(buffer, 0.35f);
            case Effect.Arrow:
                buffer = Synth.CreateBuffer(0.4);
                Synth.Pluck(buffer, 0, 150 * tune, 0.15, 0.9f, random, 0.9f);
                Synth.Noise(buffer, 0.02, 0.28, 900, 4500, 1.4f, random, t => Math.Exp(-t * 14));
                Synth.Knock(buffer, 0.26, 260 * tune, 0.09, 0.6f, random, 0.7f);
                return Synth.Normalize(buffer, 0.5f);
            case Effect.Blades:
                buffer = Synth.CreateBuffer(0.7);
                foreach (double ratio in new[] { 1, 1.47, 2.09, 2.83 }) Synth.Bell(buffer, 0, 1500 * tune * ratio, 0.5, 0.4f);
                Synth.Noise(buffer, 0, 0.12, 2000, 9000, 1.2f, random, t => Math.Exp(-t * 45));
                return Synth.Normalize(buffer, 0.4f);
            case Effect.Horn:
                buffer = Synth.CreateBuffer(2.6);
                Synth.Horn(buffer, 0, 146.8, 0.5, 0.8f);
                Synth.Horn(buffer, 0.5, 220, 1.5, 1);
                Synth.Reverberate(buffer, 0.4f);
                return Synth.Normalize(buffer, 0.7f);
            case Effect.Bell:
                buffer = Synth.CreateBuffer(4);
                foreach ((double start, double frequency) in new[] { (0.0, 523.3), (0.35, 659.3), (0.7, 784.0) }) Synth.Bell(buffer, start, frequency, 3, 0.8f);
                Synth.Reverberate(buffer, 0.3f);
                return Synth.Normalize(buffer, 0.6f);
            case Effect.Toll:
                buffer = Synth.CreateBuffer(4.5);
                Synth.Bell(buffer, 0, 196, 4.2, 1);
                Synth.Reverberate(buffer, 0.4f);
                return Synth.Normalize(buffer, 0.7f);
            case Effect.Coins:
                buffer = Synth.CreateBuffer(0.7);
                for (int i = 0; i < 5; i++) Synth.Bell(buffer, i * 0.06 + random.NextDouble() * 0.03, 2300 + random.Next(1500), 0.3, 0.7f - i * 0.08f);
                return Synth.Normalize(buffer, 0.35f);
            case Effect.Chime:
                buffer = Synth.CreateBuffer(1.6);
                Synth.Pluck(buffer, 0, 392, 1.2, 0.8f, random, 0.6f);
                Synth.Pluck(buffer, 0.14, 587.3, 1.3, 0.8f, random, 0.6f);
                Synth.Reverberate(buffer, 0.3f);
                return Synth.Normalize(buffer, 0.45f);
            case Effect.Bird:
                return CreateBird(random);
            default:
                throw new ArgumentOutOfRangeException(nameof(effect));
        }
    }

    /// <summary>A storm, as a loop.</summary>
    public static float[] CreateWind()
    {
        const double seconds = 9;
        var random = new Random(7);
        float[] buffer = Synth.CreateBuffer(seconds);
        Synth.Noise(buffer, 0, seconds, 120, 500, 1, random, t => 0.7 + 0.3 * Math.Sin(t * 0.9));
        Synth.Noise(buffer, 0, seconds, 500, 1300, 0.7f, random, t => 0.4 + 0.4 * Math.Sin(t * 1.7 + 1));
        return Synth.Normalize(Synth.MakeLoop(buffer, LoopOverlap), 0.6f);
    }

    /// <summary>A burning house, as a loop.</summary>
    public static float[] CreateFire()
    {
        const double seconds = 6;
        var random = new Random(8);
        float[] buffer = Synth.CreateBuffer(seconds);
        Synth.Noise(buffer, 0, seconds, 60, 400, 1, random, t => 0.8 + 0.2 * Math.Sin(t * 5));
        for (int i = 0; i < 70; i++) Synth.Noise(buffer, random.NextDouble() * (seconds - 0.05), 0.04, 1000, 6000, 0.3f + random.NextSingle(), random, t => Math.Exp(-t * 150));
        return Synth.Normalize(Synth.MakeLoop(buffer, LoopOverlap), 0.6f);
    }

    /// <summary>A few whistles that glide up or down.</summary>
    private static float[] CreateBird(Random random)
    {
        int count = random.Next(2, 6);
        double pitch = random.Next(2600, 4200), length = 0.06 + random.NextDouble() * 0.08, glide = random.Next(2) == 0 ? 0.35 : -0.3;
        float[] buffer = Synth.CreateBuffer(count * (length + 0.06) + 0.3);
        for (int n = 0; n < count; n++)
        {
            int offset = (int)(n * (length + 0.06) * Synth.SampleRate), samples = (int)(length * Synth.SampleRate);
            double phase = 0;
            for (int i = 0; i < samples; i++)
            {
                double part = i / (double)samples;
                phase += pitch * (1 + glide * part) / Synth.SampleRate * Math.PI * 2;
                buffer[offset + i] += (float)(Math.Sin(phase) * Math.Sin(part * Math.PI));
            }
        }
        Synth.Reverberate(buffer, 0.25f);
        return Synth.Normalize(buffer, 0.25f);
    }
}
