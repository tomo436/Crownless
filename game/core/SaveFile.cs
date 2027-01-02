using System;
using System.IO;
using Crownless.Simulation;
using Crownless.Simulation.Saving;
using Godot;

namespace Crownless;

/// <summary>Saves the game as a file on the player's computer. Nothing is transmitted.</summary>
/// <param name="number">Number of the place in the list, or 0.</param>
public sealed class SaveFile(string path, int number = 0)
{
    public int Number => number;

    /// <summary>When the file was written, or null if there is none.</summary>
    public DateTime? SavedAt => File.Exists(path) ? File.GetLastWriteTime(path) : null;

    /// <returns>What is saved here, or null if the file is missing or damaged.</returns>
    public SaveSummary? ReadSummary()
    {
        try
        {
            return File.Exists(path) ? SaveSummary.Read(File.ReadAllText(path)) : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <returns>An error message, or null if everything worked.</returns>
    public string? TrySave(GameState state)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            // Write next to it first, then replace: after a crash the old save game stays intact.
            string temporary = path + ".tmp";
            File.WriteAllText(temporary, SaveSerializer.Serialize(state));
            File.Move(temporary, path, overwrite: true);
            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning(e.ToString());
            return L.T("Saving failed: the file is not writable.");
        }
    }

    /// <returns>An error message, or null if everything worked.</returns>
    public string? TryLoad(out GameState? state)
    {
        state = null;
        if (!File.Exists(path)) return L.T("There is no saved game yet.");
        try
        {
            state = SaveSerializer.Deserialize(File.ReadAllText(path));
            return null;
        }
        catch (SaveFormatException e)
        {
            return L.T(e.Message);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning(e.ToString());
            return L.T("Loading failed: the file is not readable.");
        }
    }
}
