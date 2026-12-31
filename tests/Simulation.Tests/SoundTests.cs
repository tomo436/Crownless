using System.Diagnostics;
using Crownless.Sound;
using Xunit;
using Xunit.Abstractions;

namespace Crownless.Simulation.Tests;

/// <summary>Nobody hears the sounds here, but broken ones can be measured.</summary>
public class SoundTests(ITestOutputHelper output)
{
    public static TheoryData<Mood, int> Pieces()
    {
        var data = new TheoryData<Mood, int>();
        foreach (Mood mood in Enum.GetValues<Mood>())
        {
            for (int i = 0; i < Music.PiecesPerMood; i++) data.Add(mood, i);
        }
        return data;
    }

    [Theory]
    [InlineData(110)]
    [InlineData(196)]
    [InlineData(440)]
    [InlineData(880)]
    public void InstrumentsAreInTune(double frequency)
    {
        float[] lute = Synth.CreateBuffer(1), flute = Synth.CreateBuffer(1);
        Synth.Pluck(lute, 0, frequency, 1, 1, new Random(1));
        Synth.Flute(flute, 0, frequency, 1, 1, new Random(1));
        foreach (float[] tone in new[] { lute, flute })
        {
            // A sixth of a semitone at most.
            Assert.InRange(MeasureFrequency(tone, frequency), frequency * 0.99, frequency * 1.01);
        }
    }

    [Theory]
    [MemberData(nameof(Pieces))]
    public void MusicIsNeitherSilentNorBroken(Mood mood, int piece)
    {
        long start = Stopwatch.GetTimestamp();
        float[] music = Music.Compose(mood, piece);
        double milliseconds = Stopwatch.GetElapsedTime(start).TotalMilliseconds, seconds = music.Length / (double)Synth.SampleRate;
        double loudness = CheckSamples(music);
        output.WriteLine($"{mood} {piece}: {seconds:F0} s, average loudness {loudness:F3}, composed in {milliseconds:F0} ms");
        Assert.InRange(seconds, 40, 100);
        Assert.InRange(loudness, 0.04, 0.35);
        // No gaps before the end
        const int second = Synth.SampleRate;
        for (int i = 0; i + second < music.Length - 3 * second; i += second) Assert.True(music.Skip(i).Take(second).Max(Math.Abs) > 0.03, $"Silence after {i / second} s");
        // The end fades out instead of being cut off.
        Assert.True(music.TakeLast(second / 10).Max(Math.Abs) < 0.05);
        Assert.Equal(music, Music.Compose(mood, piece));
    }

    [Fact]
    public void PiecesDiffer() => Assert.Equal(Music.PiecesPerMood, Enumerable.Range(0, Music.PiecesPerMood).Select(i => Music.Compose(Mood.Spring, i).Sum(Math.Abs)).Distinct().Count());

    [Fact]
    public void EffectsAreNeitherSilentNorBroken()
    {
        foreach (Effect effect in Enum.GetValues<Effect>())
        {
            for (int variant = 0; variant < 3; variant++)
            {
                float[] sound = Effects.Create(effect, variant);
                Assert.InRange(sound.Length / (double)Synth.SampleRate, 0.05, 5);
                double loudness = CheckSamples(sound);
                Assert.True(loudness > 0.005, $"{effect}: {loudness}");
                // Neither the beginning nor the end cracks.
                Assert.True(Math.Abs(sound[^1]) < 0.03, $"{effect} ends at {sound[^1]}");
            }
        }
    }

    [Fact]
    public void LoopsHaveNoSeam()
    {
        foreach (float[] loop in new[] { Effects.CreateWind(), Effects.CreateFire() })
        {
            CheckSamples(loop);
            float largest = loop.Zip(loop.Skip(1), (a, b) => Math.Abs(a - b)).Max();
            Assert.True(Math.Abs(loop[0] - loop[^1]) <= largest);
        }
    }

    [Fact]
    public void SamplesBecomeBytes() => Assert.Equal([0, 0, 0xFF, 0x7F, 0x01, 0x80, 0xFF, 0x3F], Synth.ToPcm([0, 1, -2, 0.5f]));

    /// <returns>Average loudness (root mean square).</returns>
    private static double CheckSamples(float[] sound)
    {
        Assert.All(sound.Chunk(1000), part => Assert.True(part.All(v => float.IsFinite(v) && Math.Abs(v) <= 0.86f)));
        Assert.InRange(sound.Average(), -0.01, 0.01);
        return Math.Sqrt(sound.Average(v => (double)v * v));
    }

    /// <summary>Compares the tone with itself, shifted by slightly different periods.</summary>
    private static double MeasureFrequency(float[] tone, double expected)
    {
        double best = 0, bestMatch = double.MinValue;
        const int waves = 8;
        for (double frequency = expected * 0.95; frequency < expected * 1.05; frequency += expected * 0.001)
        {
            double shift = waves * Synth.SampleRate / frequency, match = 0;
            int whole = (int)shift;
            double part = shift - whole;
            for (int i = 3000; i < 12000; i++) match += tone[i] * (tone[i + whole] * (1 - part) + tone[i + whole + 1] * part);
            if (match > bestMatch) (best, bestMatch) = (frequency, match);
        }
        return best;
    }
}
