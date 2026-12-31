using Crownless.Simulation.Combat;
using Crownless.Simulation.Recruiting;
using Crownless.Simulation.World;

namespace Crownless.Simulation.People;

public enum OrderResult
{
    Ok,
    NoLeader,
    Unreachable,
    /// <summary>Has to warm up at the fire first.</summary>
    TooCold,
    /// <summary>The stranger does not want to talk any more.</summary>
    Refused,
    /// <summary>The wounded cannot attack.</summary>
    Wounded,
    /// <summary>The squad is fleeing and listens to nobody.</summary>
    Routed,
    /// <summary>Is away with a caravan or campaign.</summary>
    Travelling,
    /// <summary>Too far from the field camp.</summary>
    TooFar,
    /// <summary>You do not attack your own vassal.</summary>
    OwnVassal,
    /// <summary>First the alliance would have to be broken.</summary>
    Ally,
}

/// <summary>Orders from the player to the leader. They come before hunger and work, but not before mortal danger.</summary>
internal static class LeaderOrders
{
    /// <summary>For a building the leader walks to its door.</summary>
    public static OrderResult GoTo(GameState game, TilePos tile) =>
        Send(game, game.Map.FindStructureAt(tile)?.AccessTiles.ToList() ?? [tile], Activity.FollowingOrder);

    public static OrderResult Visit(GameState game, Neighbors.Neighbor neighbor) =>
        Send(game, neighbor.Square.ToList(), Activity.FollowingOrder);

    public static OrderResult TalkTo(GameState game, Stranger stranger)
    {
        if (!stranger.IsOpenToTalk) return OrderResult.Refused;

        TilePos place = stranger.Person.NextTile ?? stranger.Person.Tile;
        var around = new List<TilePos>();
        for (int y = -1; y <= 1; y++)
        {
            for (int x = -1; x <= 1; x++)
            {
                if ((x, y) != (0, 0)) around.Add(new TilePos(place.X + x, place.Y + y));
            }
        }
        OrderResult result = Send(game, around, Activity.GoingToTalk);
        if (result == OrderResult.Ok) game.TalkPartnerId = stranger.Id;
        return result;
    }

    public static OrderResult Attack(GameState game, Enemy enemy)
    {
        if (game.Leader is not { } leader) return OrderResult.NoLeader;
        if (leader.IsTravelling) return OrderResult.Travelling;
        if (leader.IsWounded) return OrderResult.Wounded;
        if (ResidentBehavior.IsCold(game, leader)) return OrderResult.TooCold;

        TakeProvisions(game, leader);
        Defense.StartFight(leader, enemy, Activity.FollowingAttackOrder);
        return OrderResult.Ok;
    }

    private static OrderResult Send(GameState game, IReadOnlyCollection<TilePos> goals, Activity activity)
    {
        if (game.Leader is not { } leader) return OrderResult.NoLeader;
        if (leader.IsTravelling) return OrderResult.Travelling;
        if (ResidentBehavior.IsCold(game, leader)) return OrderResult.TooCold;
        if (!Movement.TryRedirect(game, leader, goals)) return OrderResult.Unreachable;

        TakeProvisions(game, leader);
        leader.Task = default;
        leader.TargetId = 0;
        leader.Activity = activity;
        if (leader.NextTile is null) ResidentBehavior.Arrive(game, leader);
        return OrderResult.Ok;
    }

    // Otherwise an eager player could let the leader starve without noticing.
    private static void TakeProvisions(GameState game, Resident leader)
    {
        if (leader.Satiety < Resident.MaxNeed - Needs.MealValue && game.Stock.TryTakeMeal())
        {
            leader.Satiety = Needs.Clamp(leader.Satiety + Needs.MealValue);
        }
    }
}
