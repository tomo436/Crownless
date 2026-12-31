using Crownless.Simulation.People;
using Crownless.Simulation.Time;

namespace Crownless.Simulation.Recruiting;

/// <summary>A commitment to a new resident that has to be fulfilled by a certain tick.</summary>
public sealed record Promise(int ResidentId, Wish Wish, long DueTick);

internal static class Promises
{
    private const int MinTicks = 10 * GameDate.TicksPerDay;
    private const int WinterStart = (int)Season.Winter * GameDate.TicksPerSeason;

    private const float KeptReputation = 5f;
    private const float BrokenReputation = -10f;
    private const float KeptContentment = 20f;
    private const float BrokenContentment = -45f;

    /// <summary>Until the next onset of winter, but never less than ten days.</summary>
    public static long GetDueTick(GameDate date)
    {
        long winter = date.Tick - date.Tick % GameDate.TicksPerYear + WinterStart;
        return Math.Max(winter, date.Tick + MinTicks);
    }

    /// <summary>Settles all promises that are fulfilled, have expired or no longer apply to anyone.</summary>
    public static void Update(GameState game)
    {
        for (int i = game.OpenPromises.Count - 1; i >= 0; i--)
        {
            Promise promise = game.OpenPromises[i];
            Resident? resident = game.Residents.FirstOrDefault(r => r.Id == promise.ResidentId);
            bool isKept = resident is not null && Wishes.IsMet(game, promise.Wish, game.Villagers);
            if (resident is not null && !isKept && game.Date.Tick < promise.DueTick) continue;

            game.OpenPromises.RemoveAt(i);
            if (resident is null) continue;
            if (isKept) Wishes.Pay(game, promise.Wish);
            game.ChangeReputation(isKept ? KeptReputation : BrokenReputation);
            resident.Contentment = Needs.Clamp(resident.Contentment + (isKept ? KeptContentment : BrokenContentment));
            game.AddNews(new PromiseEnded(resident.Name, promise.Wish, isKept));
        }
    }
}
