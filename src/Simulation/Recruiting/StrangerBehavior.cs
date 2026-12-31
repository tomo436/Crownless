using Crownless.Simulation.Economy;
using Crownless.Simulation.Neighbors;
using Crownless.Simulation.People;
using Crownless.Simulation.Time;
using Crownless.Simulation.World;

namespace Crownless.Simulation.Recruiting;

/// <summary>Makes strangers come, camp nearby and move on again.</summary>
internal static class StrangerBehavior
{
    internal const int MaxStrangers = 3;

    /// <summary>Most ordinary strangers who stay away after many refugees.</summary>
    private const int MaxArrivalsReplaced = 6;

    private const int HomelessPercent = 40;

    // Distances from the village square in tiles.
    private const int MinArrival = 24;
    private const int MaxArrival = 34;
    private const int MinCamp = 11;
    private const int MaxCamp = 16;
    private const int PlaceAttempts = 80;

    // Unhappy residents leave the village.
    private const float LeavesBelowContentment = 15f;
    private const int LeavesPercentPerDay = 50;

    /// <summary>Once a day: someone may come, someone may leave.</summary>
    public static void StartDay(GameState game)
    {
        // Someone always comes on the second day, so that players get to know persuasion right away.
        bool isFirstVisit = game.Date.Tick == GameDate.TicksPerDay;
        if (game.Strangers.Count < MaxStrangers && (game.Random.Next(100) < ArrivalPercent(game.Date.Season) || isFirstVisit))
        {
            // Refugees come instead of the ordinary strangers, otherwise the village grows faster than it can obtain wood and coal.
            if (game.ArrivalsReplaced > 0) game.ArrivalsReplaced--;
            else TryArrive(game, game.Random.Next(100) < HomelessPercent ? StrangerKind.Homeless : StrangerKind.Wanderer);
        }
        foreach (Resident resident in game.Residents.Where(r => r is { IsLeader: false, IsChild: false, CaravanId: 0, CampaignId: 0, IsLevy: false } && r.Contentment < LeavesBelowContentment).ToList())
        {
            if (game.Random.Next(100) < LeavesPercentPerDay) LeaveVillage(game, resident);
        }
    }

    public static void Advance(GameState game, Stranger stranger)
    {
        Resident person = stranger.Person;
        bool isApproached = game.TalkPartner == stranger;
        if (person.NextTile is not null)
        {
            if (!Movement.Advance(person)) return;
            // Anyone being talked to stops walking.
            if (isApproached) ResidentBehavior.Stop(person);
            else if (person.NextTile is not null) Movement.BeginStep(game.Map, person);
            else if (stranger.IsLeaving) game.RemoveStranger(stranger);
            else ResidentBehavior.Stop(person);
            return;
        }
        if (isApproached) return;
        if (person.WaitTicks > 0)
        {
            person.WaitTicks--;
            return;
        }

        if (stranger.IsLeaving || game.Date.Tick >= stranger.LeavesTick) Leave(game, stranger);
        else Loiter(game, stranger);
    }

    public static void Leave(GameState game, Stranger stranger)
    {
        stranger.IsLeaving = true;
        ResidentBehavior.Stop(stranger.Person);
        // Without a way out the envoy simply disappears.
        if (FindPlace(game, MinArrival, MaxArrival) is not { } exit || !Walk(game, stranger.Person, exit)) game.RemoveStranger(stranger);
    }

    private static int ArrivalPercent(Season season) => season switch
    {
        Season.Spring => 55,
        Season.Winter => 15,
        _ => 35,
    };

    /// <summary>Someone flees here from a starving neighbouring village.</summary>
    public static bool TryArriveFrom(GameState game, Neighbor home)
    {
        if (game.Strangers.Count >= MaxStrangers || !TryArrive(game, StrangerKind.Refugee, home.Name)) return false;
        game.ArrivalsReplaced = Math.Min(game.ArrivalsReplaced + 1, MaxArrivalsReplaced);
        return true;
    }

    private static bool TryArrive(GameState game, StrangerKind kind, string? origin = null)
    {
        if (FindPlace(game, MinArrival, MaxArrival) is not { } entry || FindPlace(game, MinCamp, MaxCamp) is not { } camp) return false;

        GameRandom random = game.Random;
        int days = kind == StrangerKind.Wanderer ? random.Next(4, 7) : random.Next(8, 13);
        Resident person = StartingVillage.CreatePerson(game, entry);
        person.Satiety = random.Next(30, 70);
        var stranger = new Stranger
        {
            Person = person,
            Kind = kind,
            Origin = origin,
            Wish = PickWish(game, random),
            Camp = camp,
            LeavesTick = game.Date.Tick + days * GameDate.TicksPerDay,
        };
        if (!Walk(game, person, camp)) return false;

        game.AddStranger(stranger);
        game.AddNews(new StrangerArrived(person.Name, person.IsFemale, kind, origin));
        return true;
    }

    private static void LeaveVillage(GameState game, Resident resident)
    {
        Combat.Barracks.Discharge(game, resident);
        game.RemoveResident(resident);
        if (resident.Carrying is { } goods) game.Stock.Add(goods);
        resident.Carrying = null;
        resident.EmployerId = null;
        if (resident.SquadId != 0) Combat.SquadBehavior.Remove(resident);
        var stranger = new Stranger { Person = resident, FailedOffers = Stranger.MaxFailedOffers };
        game.AddStranger(stranger);
        Leave(game, stranger);
        game.AddNews(new ResidentLeft(resident.Name));
    }

    private static void Loiter(GameState game, Stranger stranger)
    {
        int range = stranger.Kind == StrangerKind.Wanderer ? 3 : 1;
        var target = new TilePos(
            stranger.Camp.X + game.Random.Next(-range, range + 1),
            stranger.Camp.Y + game.Random.Next(-range, range + 1));
        stranger.Person.WaitTicks = game.Random.Next(40, 160);
        if (game.Random.Next(2) == 0) Walk(game, stranger.Person, target);
    }

    private static bool Walk(GameState game, Resident person, TilePos target)
    {
        if (!Movement.TryStart(game, person, [target])) return false;
        person.Activity = Activity.Strolling;
        return true;
    }

    internal static TilePos? FindPlace(GameState game, int minDistance, int maxDistance)
    {
        for (int i = 0; i < PlaceAttempts; i++)
        {
            int dx = game.Random.Next(-maxDistance, maxDistance + 1), dy = game.Random.Next(-maxDistance, maxDistance + 1);
            int distance = dx * dx + dy * dy;
            var tile = new TilePos(game.Map.Start.X + dx, game.Map.Start.Y + dy);
            bool isInRange = distance >= minDistance * minDistance && distance <= maxDistance * maxDistance;
            if (isInRange && game.Map.IsWalkable(tile) && game.IsOnMainland(tile)) return tile;
        }
        return null;
    }

    private static Wish PickWish(GameState game, GameRandom random)
    {
        var wish = (Wish)random.Next(game.Date.Year == 1 ? (int)Wish.Protection : Enum.GetValues<Wish>().Length);
        // Nobody worries about winter in the desert.
        return wish == Wish.Warmth && !Climate.NeedsWinterFire(game.Climate) ? Wish.Food : wish;
    }
}
