using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Crownless.Simulation;
using Crownless.Simulation.Combat;
using Crownless.Simulation.People;
using Crownless.Simulation.Time;
using Crownless.Simulation.World;
using Crownless.Sound;
using Godot;

namespace Crownless;

/// <summary>Music and sounds. The game creates all of them itself, there are no sound files.</summary>
public partial class Audio : Node
{
    private const string MusicBus = "Music", SoundBus = "Sounds";
    private const int Voices = 8, Variants = 4;
    private const double FadeSeconds = 2.5;
    private const float SilentDb = -60, LoopDb = -8;

    // Pauses in seconds
    private const double MinRest = 12, MaxRest = 35, MinWorkPause = 0.35, MaxWorkPause = 1.4, MinBirdPause = 4, MaxBirdPause = 16;

    private readonly AudioStreamPlayer _music = new() { Bus = MusicBus };
    private readonly AudioStreamPlayer _wind = new() { Bus = SoundBus, VolumeDb = SilentDb };
    private readonly AudioStreamPlayer _fire = new() { Bus = SoundBus, VolumeDb = SilentDb };
    private readonly List<AudioStreamPlayer> _voices = [];
    private readonly Dictionary<(Effect, int), AudioStreamWav> _effects = [];

    /// <summary>Computed beforehand, because a long sound takes as much time as two pictures.</summary>
    private readonly ConcurrentDictionary<(Effect, int), float[]> _prepared = [];
    private Task<float[]>? _composing;
    private Mood _mood;
    private Mood _wanted;
    private int _piece = Random.Shared.Next(Sound.Music.PiecesPerMood);
    private double _rest = 1, _untilWork, _untilBird = MinBirdPause;

    public override void _Ready()
    {
        Task.Run(PrepareEffects);
        AddBus(MusicBus);
        AddBus(SoundBus);
        ApplyVolumes();
        // Automated checks run in silence.
        AudioServer.SetBusMute(0, Settings.IsTemporary);
        AddChild(_music);
        for (int i = 0; i < Voices; i++)
        {
            var voice = new AudioStreamPlayer { Bus = SoundBus };
            AddChild(voice);
            _voices.Add(voice);
        }
        foreach ((AudioStreamPlayer player, float[] loop) in new[] { (_wind, Effects.CreateWind()), (_fire, Effects.CreateFire()) })
        {
            AudioStreamWav stream = CreateStream(loop);
            stream.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
            stream.LoopEnd = loop.Length;
            player.Stream = stream;
            AddChild(player);
        }
    }

    public static void ApplyVolumes()
    {
        SetVolume(MusicBus, Settings.Music);
        SetVolume(SoundBus, Settings.Sounds);
    }

    public void Play(Effect effect, float volume = 1)
    {
        if (_voices.FirstOrDefault(v => !v.Playing) is not { } voice) return;
        int variant = Random.Shared.Next(Variants);
        if (!_effects.TryGetValue((effect, variant), out AudioStreamWav? stream)) _effects[(effect, variant)] = stream = CreateStream(_prepared.GetOrAdd((effect, variant), Create));
        voice.Stream = stream;
        voice.VolumeDb = Mathf.LinearToDb(Math.Max(volume, 0.001f));
        voice.Play();
    }

    private void PrepareEffects()
    {
        foreach (Effect effect in Enum.GetValues<Effect>())
        {
            for (int variant = 0; variant < Variants; variant++) _prepared.GetOrAdd((effect, variant), Create);
        }
    }

    private static float[] Create((Effect Effect, int Variant) sound) => Effects.Create(sound.Effect, sound.Variant);

    /// <summary>Plays only the most important sound, however many messages arrive at once.</summary>
    public void Play(IReadOnlyList<News> news)
    {
        Effect[] sounds = news.Select(Choose).OfType<Effect>().ToArray();
        foreach (Effect effect in new[] { Effect.Horn, Effect.Bell, Effect.Toll, Effect.Coins, Effect.Chime })
        {
            if (!sounds.Contains(effect)) continue;
            Play(effect);
            return;
        }
    }

    /// <param name="visible">The part of the world on the screen. Only what happens there can be heard.</param>
    /// <param name="isRunning">False while time stands still.</param>
    public void Update(GameState game, Rect2 visible, bool isRunning, double delta)
    {
        _wanted = game.Enemies.Any(e => e is not Animal && e.IsHunting && !e.IsLeaving) ? Mood.Battle : game.Date.Season switch
        {
            Season.Spring => Mood.Spring,
            Season.Summer => Mood.Summer,
            Season.Autumn => Mood.Autumn,
            _ => Mood.Winter,
        };
        ContinueMusic(delta);
        // The closer the camera, the louder.
        float closeness = Math.Clamp(700 / visible.Size.X, 0.15f, 1);
        Fade(_wind, isRunning && game.IsStorm, LoopDb, delta);
        Fade(_fire, isRunning && game.Map.Structures.Any(s => s.IsBurning && visible.HasPoint(WorldView.ToPixel(s.Position))), LoopDb + Mathf.LinearToDb(closeness), delta);
        if (!isRunning) return;

        _untilWork -= delta;
        if (_untilWork <= 0)
        {
            _untilWork = Random.Shared.NextDouble() * (MaxWorkPause - MinWorkPause) + MinWorkPause;
            Effect[] work = game.Residents.Where(r => r.NextTile is null && visible.HasPoint(WorldView.ToPixel(r.Tile))).Select(r => Choose(game, r)).OfType<Effect>().ToArray();
            if (work.Length > 0) Play(work[Random.Shared.Next(work.Length)], closeness);
        }
        _untilBird -= delta;
        if (_untilBird > 0) return;
        _untilBird = Random.Shared.NextDouble() * (MaxBirdPause - MinBirdPause) + MinBirdPause;
        if (game.Date.Season is Season.Spring or Season.Summer && !game.IsStorm && game.Climate != Biome.Desert) Play(Effect.Bird, closeness);
    }

    /// <summary>One piece, some silence, the next one. When a fight begins or ends, the music changes at once.</summary>
    private void ContinueMusic(double delta)
    {
        bool isWrong = _mood != _wanted && (_mood == Mood.Battle || _wanted == Mood.Battle);
        if (_music.Playing)
        {
            if (!isWrong) return;
            _music.VolumeDb -= (float)(delta / FadeSeconds * -SilentDb);
            if (_music.VolumeDb > SilentDb) return;
            _music.Stop();
            _rest = 0;
        }
        else if (isWrong) _rest = 0;

        if (_composing is { IsCompleted: true } done)
        {
            _composing = null;
            if (!done.IsCompletedSuccessfully || isWrong) return;
            _music.Stream = CreateStream(done.Result);
            _music.VolumeDb = 0;
            _music.Play();
            _rest = Random.Shared.NextDouble() * (MaxRest - MinRest) + MinRest;
            return;
        }
        _rest -= delta;
        if (_rest > 0 || _composing is not null) return;
        _mood = _wanted;
        _piece = (_piece + 1) % Sound.Music.PiecesPerMood;
        (Mood mood, int piece) = (_mood, _piece);
        // Takes a moment, so it must not hold up the picture.
        _composing = Task.Run(() => Sound.Music.Compose(mood, piece));
    }

    private static void Fade(AudioStreamPlayer player, bool isOn, float volumeDb, double delta)
    {
        if (isOn && !player.Playing) player.Play();
        if (!player.Playing) return;
        player.VolumeDb = Mathf.MoveToward(player.VolumeDb, isOn ? volumeDb : SilentDb, (float)(delta * -SilentDb / FadeSeconds));
        if (!isOn && player.VolumeDb <= SilentDb) player.Stop();
    }

    private static Effect? Choose(GameState game, Resident resident) => resident.Task.Kind switch
    {
        TaskKind.Build => Effect.Build,
        TaskKind.ChopTree => Effect.Chop,
        TaskKind.BreakStone or TaskKind.MineIron or TaskKind.MineGold => Effect.Pick,
        TaskKind.Produce when game.Map.FindStructure(resident.Task.StructureId)?.Kind == StructureKind.Smithy => Effect.Forge,
        _ => null,
    };

    private static Effect? Choose(News news) => news switch
    {
        RaidStarted or TributeDemanded or CaravanAmbushed or InvasionAnnounced or InvasionStarted or InvasionArrived or RevoltStarted or VassalThreatened or AllyThreatened
            or HelpRequested or VillageAttacked or WarDeclared or AnimalsArrived or FireBrokeOut => Effect.Horn,
        GoalReached or CoupleMarried or ChildBorn or RealmFounded or VillageJoined or VillageDefeated or DaughterFounded or InvasionRepelled or BecameFree or AllianceMade or WinterSurvived
            or CampDestroyed or LeaderSucceeded => Effect.Bell,
        ResidentDied or CaravanLost or CampaignLost or VillageSacked or BecameVassal or VassalTaken or BuildingBurnedDown or EpidemicStarted or NeighborAbandoned => Effect.Toll,
        CaravanTraded or CaravanReturned or TributeReceived or LootBrought or MerchantArrived => Effect.Coins,
        _ => Effect.Chime,
    };

    private static AudioStreamWav CreateStream(float[] samples) => new()
    {
        Format = AudioStreamWav.FormatEnum.Format16Bits,
        MixRate = Synth.SampleRate,
        Data = Synth.ToPcm(samples),
    };

    private static void AddBus(string name)
    {
        if (AudioServer.GetBusIndex(name) >= 0) return;
        AudioServer.AddBus();
        AudioServer.SetBusName(AudioServer.BusCount - 1, name);
    }

    private static void SetVolume(string bus, float volume)
    {
        int index = AudioServer.GetBusIndex(bus);
        AudioServer.SetBusVolumeDb(index, Mathf.LinearToDb(Math.Max(volume, 0.0001f)));
        AudioServer.SetBusMute(index, volume <= 0);
    }
}
