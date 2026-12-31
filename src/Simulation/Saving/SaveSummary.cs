using System.Text.Json;
using Crownless.Simulation.Time;

namespace Crownless.Simulation.Saving;

/// <summary>What a save game is about, for a list to choose from.</summary>
/// <param name="Leader">Name of the leader, empty if there is none.</param>
public sealed record SaveSummary(GameDate Date, int Residents, string Leader, int Seed)
{
    /// <summary>Looks only at the few values needed, which is much faster than loading the whole world.</summary>
    /// <returns>Null if this is no save game with a village.</returns>
    public static SaveSummary? Read(string text)
    {
        try
        {
            using JsonDocument save = JsonDocument.Parse(text);
            JsonElement residents = save.RootElement.GetProperty("Village").GetProperty("Residents");
            string leader = "";
            foreach (JsonElement resident in residents.EnumerateArray())
            {
                if (resident.TryGetProperty("IsLeader", out JsonElement isLeader) && isLeader.GetBoolean()) leader = resident.GetProperty("Name").GetString() ?? "";
            }
            return new SaveSummary(new GameDate(save.RootElement.GetProperty("Tick").GetInt64()), residents.GetArrayLength(), leader,
                save.RootElement.GetProperty("Map").GetProperty("Seed").GetInt32());
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException or ArgumentOutOfRangeException)
        {
            return null;
        }
    }
}
