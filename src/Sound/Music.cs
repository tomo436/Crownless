namespace Crownless.Sound;

public enum Mood
{
    Spring,
    Summer,
    Autumn,
    Winter,
    Battle,
}

/// <summary>
/// Composes short pieces for lute, flute and drum by simple rules: a scale, a chord for each bar, and a melody that walks from chord to chord.
/// Nothing is taken from existing music. The same number always gives the same piece.
/// </summary>
public static class Music
{
    /// <summary>So many different pieces exist for every mood.</summary>
    public const int PiecesPerMood = 4;

    private const int BarsPerPart = 8;
    private const int LowestStep = -1, HighestStep = 9;
    private const double TailSeconds = 3;

    /// <param name="Root">Frequency of the lowest note of the scale.</param>
    /// <param name="Scale">Semitones above the root.</param>
    /// <param name="Tempo">Beats per minute.</param>
    /// <param name="Chords">Step of the scale every bar of the main part is built on.</param>
    /// <param name="Contrast">The same for the middle part.</param>
    private sealed record Style(double Root, int[] Scale, int Tempo, int Beats, int[] Chords, int[] Contrast, float Drums, float Flute);

    private static readonly double[][] Rhythms = [[1, 1, 1], [2, 1], [1.5, 0.5, 1], [1, 0.5, 0.5, 1], [1, 2]];
    private static readonly double[][] FastRhythms = [[1, 1, 1, 1], [1, 0.5, 0.5, 1, 1], [1.5, 0.5, 1, 1], [0.5, 0.5, 1, 0.5, 0.5, 1]];

    private static Style GetStyle(Mood mood) => mood switch
    {
        // Ionian on G
        Mood.Spring => new(196, [0, 2, 4, 5, 7, 9, 11], 104, 3, [0, 3, 4, 0, 0, 5, 4, 0], [3, 0, 3, 4, 3, 0, 1, 4], 0, 0.35f),
        // Mixolydian on D
        Mood.Summer => new(146.8, [0, 2, 4, 5, 7, 9, 10], 112, 3, [0, 6, 0, 3, 0, 6, 6, 0], [3, 3, 0, 0, 6, 3, 6, 6], 0.18f, 0.4f),
        // Dorian on E
        Mood.Autumn => new(164.8, [0, 2, 3, 5, 7, 9, 10], 88, 3, [0, 6, 0, 3, 0, 2, 6, 0], [2, 6, 0, 0, 3, 0, 6, 6], 0, 0.35f),
        // Aeolian on A
        Mood.Winter => new(220, [0, 2, 3, 5, 7, 8, 10], 72, 3, [0, 5, 6, 0, 0, 3, 6, 0], [5, 2, 6, 0, 5, 3, 6, 6], 0, 0.3f),
        // Dorian on D, in four
        Mood.Battle => new(146.8, [0, 2, 3, 5, 7, 9, 10], 138, 4, [0, 0, 6, 0, 0, 2, 6, 0], [3, 3, 0, 0, 5, 6, 0, 6], 0.6f, 0),
        _ => throw new ArgumentOutOfRangeException(nameof(mood)),
    };

    private readonly record struct Note(double Beat, double Length, int Step);

    /// <returns>Samples from -1 to 1, about a minute long.</returns>
    public static float[] Compose(Mood mood, int piece)
    {
        Style style = GetStyle(mood);
        var random = new Random((int)mood * 1000 + piece);
        List<Note> main = WriteMelody(style, style.Chords, random, endsAtHome: true), contrast = WriteMelody(style, style.Contrast, random, endsAtHome: false);
        (List<Note> Melody, int[] Chords, bool HasFlute)[] parts =
            [(main, style.Chords, false), (main, style.Chords, true), (contrast, style.Contrast, false), (main, style.Chords, true)];

        double beat = 60.0 / style.Tempo, part = BarsPerPart * style.Beats * beat;
        float[] buffer = Synth.CreateBuffer(part * parts.Length + TailSeconds);
        for (int i = 0; i < parts.Length; i++)
        {
            foreach (Note note in parts[i].Melody)
            {
                double start = i * part + note.Beat * beat, frequency = GetFrequency(style, note.Step + style.Scale.Length);
                Synth.Pluck(buffer, start + random.NextDouble() * 0.012, frequency, Math.Max(1.1, note.Length * beat * 1.6), note.Beat % style.Beats == 0 ? 0.55f : 0.45f, random, 0.7f);
                if (parts[i].HasFlute && style.Flute > 0) Synth.Flute(buffer, start, frequency, note.Length * beat * 0.95, style.Flute, random);
            }
            for (int bar = 0; bar < BarsPerPart; bar++) Accompany(buffer, style, parts[i].Chords[bar], i * part + bar * style.Beats * beat, beat, random);
        }
        // The last chord, one note after the other
        int[] last = [0, 4, 7, 9];
        for (int i = 0; i < last.Length; i++) Synth.Pluck(buffer, part * parts.Length + i * 0.07, GetFrequency(style, last[i]), 2.8, 0.45f, random, 0.5f);

        Synth.Reverberate(buffer, 0.3f);
        return Synth.Normalize(buffer);
    }

    internal static double GetFrequency(int[] scale, double root, int step)
    {
        int octave = (int)Math.Floor(step / (double)scale.Length);
        return root * Math.Pow(2, octave + scale[step - octave * scale.Length] / 12.0);
    }

    private static double GetFrequency(Style style, int step) => GetFrequency(style.Scale, style.Root, step);

    /// <summary>Every bar begins with a note of its chord, the others mostly go on by one step. Halfway the melody takes a breath.</summary>
    private static List<Note> WriteMelody(Style style, int[] chords, Random random, bool endsAtHome)
    {
        var notes = new List<Note>();
        double[][] rhythms = style.Beats == 4 ? FastRhythms : Rhythms;
        // Two rhythms per part that take turns are easier to remember than a new one in every bar.
        double[][] motif = [rhythms[random.Next(rhythms.Length)], rhythms[random.Next(rhythms.Length)]];
        int step = 4;
        for (int bar = 0; bar < BarsPerPart; bar++)
        {
            bool isEnd = bar == BarsPerPart - 1, isBreath = bar == BarsPerPart / 2 - 1;
            double beat = bar * style.Beats;
            if (isEnd)
            {
                notes.Add(new Note(beat, style.Beats, endsAtHome ? NearestOf(step, 0) : NearestOf(step, chords[bar])));
                break;
            }
            double[] rhythm = isBreath ? [style.Beats - 1, 1] : motif[bar % 2];
            for (int i = 0; i < rhythm.Length; i++)
            {
                if (i == 0) step = NearestOf(step + random.Next(-2, 3), chords[bar], chords[bar] + 2, chords[bar] + 4);
                else step += random.Next(6) switch { 0 => 2, 1 => -2, 2 or 3 => 1, _ => -1 };
                if (step > HighestStep) step -= 3;
                if (step < LowestStep) step += 3;
                notes.Add(new Note(beat, rhythm[i], step));
                beat += rhythm[i];
            }
        }
        return notes;

        // The nearest of these steps in any octave within reach
        int NearestOf(int from, params int[] steps) => Enumerable.Range(LowestStep, HighestStep - LowestStep + 1)
            .Where(s => steps.Any(t => (s - t) % style.Scale.Length == 0)).MinBy(s => Math.Abs(s - from));
    }

    /// <summary>A bass note, then the other notes of the chord.</summary>
    private static void Accompany(float[] buffer, Style style, int chord, double start, double beat, Random random)
    {
        // High chords are played an octave lower, otherwise they would get in the way of the melody.
        int root = chord > 4 ? chord - style.Scale.Length : chord;
        Synth.Pluck(buffer, start, GetFrequency(style, root) / 2, beat * style.Beats, 0.6f, random, 0.3f);
        for (int i = 1; i < style.Beats; i++)
        {
            int tone = root + (i == 1 ? 4 : i == 2 ? 2 : 4);
            Synth.Pluck(buffer, start + i * beat, GetFrequency(style, tone), beat * 2, 0.26f, random, 0.35f);
        }
        if (style.Drums == 0) return;
        Synth.Drum(buffer, start, style.Drums, random);
        for (int i = 1; i < style.Beats; i++) Synth.Drum(buffer, start + i * beat, style.Drums * (i == 2 && style.Beats == 4 ? 0.8f : 0.45f), random, 110);
        if (style.Beats == 4) Synth.Drum(buffer, start + 3.5 * beat, style.Drums * 0.4f, random, 110);
    }
}
