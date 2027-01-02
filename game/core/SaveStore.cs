using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;

namespace Crownless;

/// <summary>All save games of the player: one for the quick keys, one the game writes itself, and several to choose from.</summary>
/// <param name="path">File of the quick save. The others lie next to it.</param>
public sealed class SaveStore(string path)
{
    private const int SlotCount = 5;

    public static string DefaultPath => ProjectSettings.GlobalizePath("user://saves/savegame.json");

    public SaveFile Quick { get; } = new(path);
    public SaveFile Auto { get; } = new(AddSuffix(path, "auto"));
    public IReadOnlyList<SaveFile> Slots { get; } = Enumerable.Range(1, SlotCount).Select(i => new SaveFile(AddSuffix(path, i.ToString()), i)).ToArray();

    /// <summary>The save game written last, or null if there is none.</summary>
    public SaveFile? Newest => Slots.Prepend(Auto).Prepend(Quick).Where(f => f.SavedAt is not null).MaxBy(f => f.SavedAt);

    private static string AddSuffix(string path, string suffix) =>
        Path.Combine(Path.GetDirectoryName(path) ?? "", $"{Path.GetFileNameWithoutExtension(path)}_{suffix}{Path.GetExtension(path)}");
}
