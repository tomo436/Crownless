using Crownless.Simulation.People;
using Crownless.Simulation.Recruiting;
using Crownless.Simulation.Time;
using Crownless.Simulation.World;

namespace Crownless.Simulation.Realms;

/// <summary>Someone from another village who comes to your campfire, waits for an answer and goes home.</summary>
public abstract class Herald
{
    public required Resident Person { get; init; }

    public int Id => Person.Id;

    /// <summary>Goes home then even without an answer. Applies only after arrival.</summary>
    public long LeavesTick { get; internal set; }

    /// <summary>Stands by the fire and waits.</summary>
    public bool IsWaiting { get; internal set; }

    public bool IsLeaving { get; internal set; }
}

/// <summary>The way of a herald to the campfire and home again.</summary>
internal static class HeraldWalk
{
    public enum Result
    {
        Walking,
        /// <summary>Has just reached the fire.</summary>
        Arrived,
        Waiting,
        /// <summary>Waited long enough without an answer.</summary>
        OutOfPatience,
        /// <summary>Has left the area.</summary>
        Gone,
    }

    public const int StayDays = 2;

    // Distances from the village square in tiles
    private const int MinArrival = 24;
    private const int MaxArrival = 34;

    /// <returns>Someone who is on the way to the fire, or null if there is no way.</returns>
    public static Resident? TryCreate(GameState game)
    {
        if (StrangerBehavior.FindPlace(game, MinArrival, MaxArrival) is not { } entry) return null;
        Resident person = StartingVillage.CreatePerson(game, entry);
        return TryWalkToFire(game, person) ? person : null;
    }

    /// <summary>Once per tick.</summary>
    public static Result Advance(GameState game, Herald herald)
    {
        Resident person = herald.Person;
        if (person.NextTile is not null)
        {
            if (!Movement.Advance(person)) return Result.Walking;
            if (person.NextTile is not null)
            {
                Movement.BeginStep(game.Map, person);
                return Result.Walking;
            }
            return herald.IsLeaving ? Result.Gone : Arrive(game, herald);
        }
        if (herald.IsLeaving) return Leave(game, herald);
        if (herald.IsWaiting) return game.Date.Tick >= herald.LeavesTick ? Result.OutOfPatience : Result.Waiting;
        // If a herald stands still on the way, the path was built over. Without a path to the fire the message is called out from there.
        return !TryWalkToFire(game, person) || person.NextTile is null ? Arrive(game, herald) : Result.Walking;
    }

    /// <returns><see cref="Result.Gone"/> if there is no way out. The herald then simply disappears.</returns>
    public static Result Leave(GameState game, Herald herald)
    {
        herald.IsWaiting = false;
        herald.IsLeaving = true;
        if (herald.Person.NextTile is not null) Movement.KeepOnlyCurrentStep(herald.Person);
        return StrangerBehavior.FindPlace(game, MinArrival, MaxArrival) is not { } exit || !Movement.TryRedirect(game, herald.Person, [exit]) || herald.Person.NextTile is null ? Result.Gone : Result.Walking;
    }

    private static Result Arrive(GameState game, Herald herald)
    {
        ResidentBehavior.Stop(herald.Person);
        herald.IsWaiting = true;
        herald.LeavesTick = game.Date.Tick + StayDays * GameDate.TicksPerDay;
        return Result.Arrived;
    }

    private static bool TryWalkToFire(GameState game, Resident person) => Movement.TryStart(game, person,
        game.Map.Structures.Where(s => s.Kind == StructureKind.Campfire).SelectMany(s => s.AccessTiles).ToList());
}
