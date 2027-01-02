using System;
using Godot;

namespace Crownless;

/// <summary>Remembers the player's choices beyond a single game. The file stays on the player's computer.</summary>
public static class Settings
{
    private const string FilePath = "user://settings.cfg";
    private const string Display = "display", Sound = "sound";
    private const float DefaultVolume = 0.6f;

    /// <summary>For tests: neither reads nor changes what the player has chosen.</summary>
    public static bool IsTemporary { get; set; }

    /// <summary>The chosen language, English until the player decides otherwise.</summary>
    public static string Language { get; private set; } = L.English;

    public static bool IsFullscreen { get; private set; }

    /// <summary>Whether it gets dark in the evening.</summary>
    public static bool HasNights { get; private set; } = true;

    /// <summary>Volume of the music from 0 to 1.</summary>
    public static float Music { get; private set; } = DefaultVolume;

    /// <summary>Volume of all other sounds from 0 to 1.</summary>
    public static float Sounds { get; private set; } = DefaultVolume;

    public static void Load()
    {
        var file = new ConfigFile();
        if (IsTemporary || file.Load(FilePath) != Error.Ok) return;
        Language = file.GetValue(Display, "language", L.English).AsString();
        IsFullscreen = file.GetValue(Display, "fullscreen", false).AsBool();
        HasNights = file.GetValue(Display, "nights", true).AsBool();
        Music = ReadVolume(file, "music");
        Sounds = ReadVolume(file, "sounds");
    }

    public static void SetLanguage(string language) => Save(() => Language = language);

    public static void SetFullscreen(bool isFullscreen) => Save(() => IsFullscreen = isFullscreen);

    public static void SetNights(bool hasNights) => Save(() => HasNights = hasNights);

    public static void SetMusic(float volume) => Save(() => Music = Math.Clamp(volume, 0, 1));

    public static void SetSounds(float volume) => Save(() => Sounds = Math.Clamp(volume, 0, 1));

    private static float ReadVolume(ConfigFile file, string key) => Math.Clamp(file.GetValue(Sound, key, DefaultVolume).AsSingle(), 0, 1);

    private static void Save(Action change)
    {
        change();
        if (IsTemporary) return;
        var file = new ConfigFile();
        file.Load(FilePath);
        file.SetValue(Display, "language", Language);
        file.SetValue(Display, "fullscreen", IsFullscreen);
        file.SetValue(Display, "nights", HasNights);
        file.SetValue(Sound, "music", Music);
        file.SetValue(Sound, "sounds", Sounds);
        if (file.Save(FilePath) is var error and not Error.Ok) GD.PushWarning($"Settings could not be saved: {error}");
    }
}
