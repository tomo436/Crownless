using Crownless.Simulation.Combat;
using Crownless.Simulation.Trade;
using Crownless.Simulation.World;

namespace Crownless.Simulation.People;

/// <summary>Decides what a resident does next: needs first, then work, then leisure.</summary>
internal static class ResidentBehavior
{
    private const float HungryBelow = 40f;
    private const float ColdBelow = 35f;
    private const float WarmEnough = 95f;

    // Work in progress is interrupted only from here on, otherwise nothing would ever get done in winter.
    private const float StarvingBelow = 15f;
    private const float FreezingBelow = 20f;

    private const int FireRange = 2;
    private const int MealTicks = 20;
    private const int HideTicks = 100;
    private const int RestingTicks = 100;
    private const int AwaitOrderTicks = 200;
    private const int MaxTalkTicks = 600;
    private const int StrollRangeX = 9;
    private const int StrollRangeY = 5;

    public static bool IsNearFire(GameState game, Resident resident) =>
        // Caravans and campaigns make their own fire on the road.
        resident.IsTravelling
        || CampaignBehavior.IsAway(game, resident)
        || (game.FireBurns && game.Map.Structures.Any(s => s.Kind == StructureKind.Campfire && s.DistanceTo(resident.Tile) <= FireRange))
        || Neighbors.NeighborBehavior.IsAtFire(game, resident.Tile);

    public static void Advance(GameState game, Resident resident)
    {
        if (resident.IsWounded && resident.Health >= Fighting.RecoveredAbove) resident.IsWounded = false;
        if (CaravanBehavior.Advance(game, resident) || CampaignBehavior.Advance(game, resident)) return;
        if (resident.SquadId != 0)
        {
            if (SquadBehavior.Advance(game, resident)) return;
        }
        else if (Defense.Advance(game, resident)) return;
        if (resident.NextTile is not null)
        {
            Walk(game, resident);
            return;
        }

        bool isInterrupted = resident.Activity switch
        {
            Activity.Working or Activity.Training => CannotGoOn(game, resident),
            Activity.AwaitingOrder => IsCold(game, resident, FreezingBelow),
            Activity.Talking => IsCold(game, resident, FreezingBelow) || game.TalkPartner is null,
            _ => false,
        };
        if (isInterrupted) Stop(resident);
        if (resident.WaitTicks > 0)
        {
            resident.WaitTicks--;
            return;
        }

        switch (resident.Activity)
        {
            case Activity.Eating:
                if (game.Stock.TryTakeMeal())
                {
                    resident.Satiety = Needs.Clamp(resident.Satiety + Needs.MealValue);
                    resident.HasSaltedFood = Work.TrySaltMeal(game);
                    // Unpaid soldiers get a second portion while there is enough.
                    if (resident.Soldier != SoldierKind.None && !resident.IsPaid) game.Stock.TryTakeMeal();
                }
                Work.TryTakeTool(game, resident);
                Work.TryTakeClothes(game, resident);
                break;
            case Activity.Warming:
                if (game.FireBurns && resident.Warmth < WarmEnough && !IsHungry(game, resident)) return;
                break;
            case Activity.Working:
                Work.Complete(game, resident);
                break;
            case Activity.Training:
                Barracks.CompleteDrill(game, resident);
                break;
        }
        Stop(resident);
        if (!game.Pathfinder.IsBusy) Decide(game, resident);
    }

    // Without supplies or a fire the walk is not worthwhile.
    private static bool IsHungry(GameState game, Resident resident, float below = HungryBelow) =>
        resident.Satiety < below && game.Stock.Food > 0;

    internal static bool IsCold(GameState game, Resident resident, float below = ColdBelow) =>
        resident.Warmth < below && game.FireBurns;

    internal static bool CannotGoOn(GameState game, Resident resident) =>
        IsHungry(game, resident, StarvingBelow) || IsCold(game, resident, FreezingBelow);

    private static void Walk(GameState game, Resident resident)
    {
        if (!Movement.Advance(resident)) return;

        bool isInterrupted = resident.Activity switch
        {
            Activity.Strolling => IsHungry(game, resident) || IsCold(game, resident),
            Activity.GoingToWork or Activity.GoingToTrain => CannotGoOn(game, resident),
            Activity.FollowingOrder => IsCold(game, resident, FreezingBelow),
            Activity.GoingToTalk => IsCold(game, resident, FreezingBelow) || game.TalkPartner is null,
            _ => false,
        };
        if (isInterrupted) Stop(resident);
        else if (resident.NextTile is null) Arrive(game, resident);
        else Movement.BeginStep(game.Map, resident);
    }

    internal static void Arrive(GameState game, Resident resident)
    {
        (resident.Activity, resident.WaitTicks) = resident.Activity switch
        {
            Activity.GoingToEat => (Activity.Eating, MealTicks),
            Activity.GoingToFire => (Activity.Warming, 0),
            Activity.GoingToWork => (Activity.Working, Work.GetDuration(game, resident)),
            Activity.FollowingOrder => (Activity.AwaitingOrder, AwaitOrderTicks),
            Activity.GoingToTalk => (Activity.Talking, MaxTalkTicks),
            Activity.Fleeing => (Activity.Fleeing, HideTicks),
            Activity.GoingToTrain => (Activity.Training, Barracks.DrillTicks),
            Activity.GoingToRest => (Activity.Resting, RestingTicks),
            Activity.GoingToCaravan => (Activity.Loading, CaravanBehavior.LoadingTicks),
            _ => (Activity.Idle, RestTicks(game)),
        };
    }

    private static void Decide(GameState game, Resident resident)
    {
        // Squad members get something to do there in the next tick.
        if (resident.SquadId != 0 || TryMeetNeeds(game, resident)) return;
        if (!resident.IsFit)
        {
            if (!TryGoTo(game, resident, StructureKind.Campfire, Activity.GoingToRest)) resident.WaitTicks = RestTicks(game);
            return;
        }
        if (Disasters.FireBehavior.TryFight(game, resident)) return;
        // Children only play.
        if (!resident.IsChild && resident.Soldier != SoldierKind.None && resident.Carrying is null)
        {
            if (!Barracks.TryTrain(game, resident)) resident.WaitTicks = RestTicks(game);
            return;
        }
        if (resident is { CaravanId: not 0, Carrying: null })
        {
            if (!CaravanBehavior.TryGather(game, resident)) resident.WaitTicks = RestTicks(game);
            return;
        }
        if (!resident.IsChild && Work.TryStart(game, resident)) return;
        if (game.Random.Next(2) == 0 || !TryStroll(game, resident)) resident.WaitTicks = RestTicks(game);
    }

    /// <param name="isUrgent">Only if it becomes life-threatening.</param>
    internal static bool TryMeetNeeds(GameState game, Resident resident, bool isUrgent = false)
    {
        bool hungry = IsHungry(game, resident, isUrgent ? StarvingBelow : HungryBelow);
        bool cold = IsCold(game, resident, isUrgent ? FreezingBelow : ColdBelow);
        bool eatFirst = hungry && (!cold || resident.Satiety <= resident.Warmth);

        if (eatFirst && TryGoTo(game, resident, StructureKind.Storage, Activity.GoingToEat)) return true;
        if (cold && TryGoTo(game, resident, StructureKind.Campfire, Activity.GoingToFire)) return true;
        return hungry && !eatFirst && TryGoTo(game, resident, StructureKind.Storage, Activity.GoingToEat);
    }

    private static int RestTicks(GameState game) => game.Random.Next(20, 80);

    private static bool TryGoTo(GameState game, Resident resident, StructureKind kind, Activity activity)
    {
        List<TilePos> places = game.Map.Structures.Where(s => s.Kind == kind && s.IsBuilt).SelectMany(s => s.AccessTiles).ToList();
        HashSet<TilePos> taken = game.Residents.Where(r => r != resident).Select(r => r.Destination).ToHashSet();
        List<TilePos> free = places.Where(p => !taken.Contains(p)).ToList();

        // Preferably a free place, several share one if need be.
        return TryWalk(game, resident, free, activity) || TryWalk(game, resident, places, activity);
    }

    private static bool TryStroll(GameState game, Resident resident)
    {
        var target = new TilePos(
            game.Map.Start.X + game.Random.Next(-StrollRangeX, StrollRangeX + 1),
            game.Map.Start.Y + game.Random.Next(-StrollRangeY, StrollRangeY + 1));
        return target != resident.Tile && TryWalk(game, resident, [target], Activity.Strolling);
    }

    internal static bool TryWalk(
        GameState game, Resident resident, IReadOnlyCollection<TilePos> goals, Activity activity, WorkTask task = default)
    {
        if (!Movement.TryStart(game, resident, goals)) return false;

        resident.Activity = activity;
        resident.Task = task;
        if (resident.NextTile is null) Arrive(game, resident);
        return true;
    }

    /// <summary>Breaks off what they are doing without jumping back in mid-step.</summary>
    internal static void Release(Resident resident)
    {
        Movement.KeepOnlyCurrentStep(resident);
        resident.WaitTicks = 0;
        resident.Task = default;
        resident.TargetId = 0;
        resident.Activity = resident.NextTile is null ? Activity.Idle : Activity.Strolling;
    }

    internal static void Stop(Resident resident)
    {
        resident.Halt();
        resident.Activity = Activity.Idle;
        resident.TargetId = 0;
        resident.Task = default;
    }
}
