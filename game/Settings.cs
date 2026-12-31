using Godot;

namespace Crownless;

/// <summary>Remembers the player's choices beyond a single game. The file stays on the player's computer.</summary>
public static class Settings
{
    private const string FilePath = "user://settings.cfg";
    private const string Section = "display";
    private const string LanguageKey = "language";

    /// <summary>The chosen language, English until the player decides otherwise.</summary>
    public static string LoadLanguage()
    {
        var file = new ConfigFile();
        return file.Load(FilePath) == Error.Ok ? file.GetValue(Section, LanguageKey, L.English).AsString() : L.English;
    }

    public static void SaveLanguage(string language)
    {
        var file = new ConfigFile();
        file.Load(FilePath);
        file.SetValue(Section, LanguageKey, language);
        if (file.Save(FilePath) is var error and not Error.Ok) GD.PushWarning($"Settings could not be saved: {error}");
    }
}
