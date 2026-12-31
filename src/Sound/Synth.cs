namespace Crownless.Sound;

/// <summary>Instruments and noises made of nothing but numbers. All of them add themselves to a buffer of samples from -1 to 1.</summary>
public static class Synth
{
    public const int SampleRate = 22050;

    private const float Tau = MathF.PI * 2;

    public static float[] CreateBuffer(double seconds) => new float[(int)(seconds * SampleRate)];

    /// <summary>A plucked string like that of a lute: noise that circles in a delay line and loses its brightness (Karplus-Strong).</summary>
    /// <param name="brightness">From 0 (soft) to 1 (hard).</param>
    public static void Pluck(float[] buffer, double start, double frequency, double seconds, float volume, Random random, float brightness = 0.5f)
    {
        double period = SampleRate / frequency;
        int length = (int)(seconds * SampleRate), burst = (int)Math.Ceiling(period) + 1;
        var tone = new float[length + burst];
        float smooth = 0, sum = 0;
        for (int i = 0; i < burst; i++)
        {
            smooth += (random.NextSingle() * 2 - 1 - smooth) * (0.2f + 0.8f * brightness);
            tone[i] = smooth;
            sum += smooth;
        }
        // Without its mean the noise does not push the string to one side.
        for (int i = 0; i < burst; i++) tone[i] -= sum / burst;

        // Averaging two neighbours delays the tone by half a sample.
        double delay = period - 0.5;
        int whole = (int)delay;
        float part = (float)(delay - whole);
        float loss = MathF.Pow(0.001f, (float)(period / SampleRate / Math.Max(seconds, 0.05)));
        float last = 0;
        for (int i = burst; i < tone.Length; i++)
        {
            float delayed = tone[i - whole] * (1 - part) + tone[i - whole - 1] * part;
            tone[i] = loss * 0.5f * (delayed + last);
            last = delayed;
        }
        Add(buffer, start, tone, volume, fadeOut: 0.03);
    }

    /// <summary>A wooden flute: few overtones, a slow vibrato and some breath.</summary>
    public static void Flute(float[] buffer, double start, double frequency, double seconds, float volume, Random random)
    {
        var tone = CreateBuffer(seconds);
        double phase = 0;
        float breath = 0;
        for (int i = 0; i < tone.Length; i++)
        {
            double time = i / (double)SampleRate;
            double vibrato = 1 + 0.004 * Math.Min(1, time * 2) * Math.Sin(Tau * 5 * time);
            phase += frequency * vibrato / SampleRate * Tau;
            breath += (random.NextSingle() * 2 - 1 - breath) * 0.25f;
            float attack = (float)Math.Min(1, time / 0.06), release = (float)Math.Min(1, (seconds - time) / 0.09);
            tone[i] = ((float)(Math.Sin(phase) + 0.22 * Math.Sin(2 * phase) + 0.08 * Math.Sin(3 * phase)) + breath * 0.06f) * attack * release * 0.7f;
        }
        Add(buffer, start, tone, volume);
    }

    /// <summary>A frame drum: a low tone that drops quickly, with a short slap.</summary>
    public static void Drum(float[] buffer, double start, float volume, Random random, double frequency = 75)
    {
        var tone = CreateBuffer(0.4);
        double phase = 0;
        for (int i = 0; i < tone.Length; i++)
        {
            double time = i / (double)SampleRate;
            phase += frequency * (1 + 1.2 * Math.Exp(-time * 35)) / SampleRate * Tau;
            tone[i] = (float)(Math.Sin(phase) * Math.Exp(-time * 11) + (random.NextDouble() * 2 - 1) * 0.3 * Math.Exp(-time * 90));
        }
        Add(buffer, start, tone, volume, fadeOut: 0.03);
    }

    /// <summary>A bell: several tones that do not fit together quite like those of a string.</summary>
    public static void Bell(float[] buffer, double start, double frequency, double seconds, float volume)
    {
        (double Ratio, double Volume, double Decay)[] tones = [(0.5, 0.35, 1), (1, 0.6, 1.3), (1.2, 0.35, 1.8), (1.5, 0.2, 2.2), (2, 0.35, 2.6), (2.67, 0.15, 4), (4.1, 0.08, 7)];
        var tone = CreateBuffer(seconds);
        for (int i = 0; i < tone.Length; i++)
        {
            double time = i / (double)SampleRate, value = 0;
            foreach ((double ratio, double strength, double decay) in tones) value += strength * Math.Sin(Tau * frequency * ratio * time) * Math.Exp(-time * decay * 3 / seconds);
            tone[i] = (float)(value * Math.Min(1, time / 0.002) * 0.6);
        }
        Add(buffer, start, tone, volume, fadeOut: 0.1);
    }

    /// <summary>A blown horn that needs a moment to find its tone.</summary>
    public static void Horn(float[] buffer, double start, double frequency, double seconds, float volume)
    {
        var tone = CreateBuffer(seconds);
        double phase = 0;
        for (int i = 0; i < tone.Length; i++)
        {
            double time = i / (double)SampleRate, open = Math.Min(1, time / 0.12) * Math.Min(1, (seconds - time) / 0.2), value = 0;
            phase += frequency * (1 - 0.06 * Math.Exp(-time * 18)) / SampleRate * Tau;
            // The louder the horn, the more overtones.
            for (int n = 1; n <= 8; n++) value += Math.Sin(n * phase) * Math.Pow(0.45 + 0.25 * open, n - 1) / 2;
            tone[i] = (float)(value * open * 0.7);
        }
        Add(buffer, start, tone, volume);
    }

    /// <summary>A knock: noise and a short tone that both fade quickly.</summary>
    /// <param name="hardness">Share of the noise from 0 to 1.</param>
    public static void Knock(float[] buffer, double start, double frequency, double seconds, float volume, Random random, float hardness = 0.5f)
    {
        var tone = CreateBuffer(seconds);
        float smooth = 0;
        for (int i = 0; i < tone.Length; i++)
        {
            double time = i / (double)SampleRate, fade = Math.Exp(-time * 7 / seconds);
            smooth += (random.NextSingle() * 2 - 1 - smooth) * 0.5f;
            tone[i] = (float)((Math.Sin(Tau * frequency * time) + 0.4 * Math.Sin(Tau * frequency * 2.76 * time)) * (1 - hardness) * fade + smooth * hardness * Math.Exp(-time * 30 / seconds));
        }
        Add(buffer, start, tone, volume, fadeOut: 0.01);
    }

    /// <summary>Noise between two frequencies with a loudness of its own.</summary>
    /// <param name="shape">Loudness from 0 to 1 at a time in seconds.</param>
    public static void Noise(float[] buffer, double start, double seconds, double low, double high, float volume, Random random, Func<double, double> shape)
    {
        var tone = CreateBuffer(seconds);
        float a = 1 - MathF.Exp((float)(-Tau * high / SampleRate)), b = 1 - MathF.Exp((float)(-Tau * low / SampleRate));
        float below = 0, belowLow = 0;
        for (int i = 0; i < tone.Length; i++)
        {
            below += (random.NextSingle() * 2 - 1 - below) * a;
            belowLow += (below - belowLow) * b;
            tone[i] = (below - belowLow) * (float)shape(i / (double)SampleRate);
        }
        Add(buffer, start, tone, volume);
    }

    /// <summary>Lets a buffer sound like in a hall (four echoes that keep repeating, then two that blur them).</summary>
    public static void Reverberate(float[] buffer, float strength)
    {
        var hall = new float[buffer.Length];
        foreach (int delay in new[] { 1116, 1277, 1422, 1617 })
        {
            var echo = new float[delay];
            float soft = 0;
            for (int i = 0; i < buffer.Length; i++)
            {
                float value = echo[i % delay];
                soft += (value - soft) * 0.6f;
                echo[i % delay] = buffer[i] + soft * 0.8f;
                hall[i] += value * 0.25f;
            }
        }
        foreach (int delay in new[] { 225, 556 })
        {
            var echo = new float[delay];
            for (int i = 0; i < hall.Length; i++)
            {
                float value = echo[i % delay], input = hall[i];
                echo[i % delay] = input + value * 0.5f;
                hall[i] = value - input * 0.5f;
            }
        }
        for (int i = 0; i < buffer.Length; i++) buffer[i] += hall[i] * strength;
    }

    /// <summary>Brings the loudest sample to a certain value.</summary>
    public static float[] Normalize(float[] buffer, float peak = 0.85f)
    {
        float loudest = 0;
        foreach (float value in buffer) loudest = Math.Max(loudest, Math.Abs(value));
        if (loudest == 0) return buffer;
        for (int i = 0; i < buffer.Length; i++) buffer[i] *= peak / loudest;
        return buffer;
    }

    /// <summary>Makes the end flow into the beginning without a break. The result is shorter by the overlap.</summary>
    public static float[] MakeLoop(float[] buffer, double overlapSeconds)
    {
        int overlap = (int)(overlapSeconds * SampleRate), length = buffer.Length - overlap;
        float[] loop = buffer[..length];
        for (int i = 0; i < overlap; i++)
        {
            // Noise keeps its loudness this way, unlike with a straight line.
            float part = i / (float)overlap * MathF.PI / 2;
            loop[i] = buffer[i] * MathF.Sin(part) + buffer[length + i] * MathF.Cos(part);
        }
        return loop;
    }

    /// <summary>16 bit samples, the lower byte first.</summary>
    public static byte[] ToPcm(float[] buffer)
    {
        var bytes = new byte[buffer.Length * 2];
        for (int i = 0; i < buffer.Length; i++)
        {
            short value = (short)(Math.Clamp(buffer[i], -1, 1) * short.MaxValue);
            bytes[2 * i] = (byte)value;
            bytes[2 * i + 1] = (byte)(value >> 8);
        }
        return bytes;
    }

    private static void Add(float[] buffer, double start, float[] tone, float volume, double fadeOut = 0)
    {
        int offset = (int)(start * SampleRate), fade = (int)(fadeOut * SampleRate);
        for (int i = 0; i < tone.Length && offset + i < buffer.Length; i++)
        {
            float end = fade == 0 ? 1 : Math.Min(1, (tone.Length - i) / (float)fade);
            buffer[offset + i] += tone[i] * volume * end;
        }
    }
}
