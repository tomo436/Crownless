using Crownless.Simulation.Economy;
using Crownless.Simulation.Neighbors;
using Crownless.Simulation.People;
using Crownless.Simulation.Realms;
using Crownless.Simulation.Time;
using Crownless.Simulation.Trade;
using Crownless.Simulation.World;

namespace Crownless.Simulation.Combat;

/// <summary>The army of a foreign kingdom: gathers, marches to your village, attacks and withdraws.</summary>
internal static class InvasionBehavior
{
    // Size
    public const int MinSize = 4;
    private const int MaxSize = 50;

    /// <summary>Against you a kingdom calls more people to arms than usually fight in its villages.</summary>
    private const double CapitalShare = 1.5;
    private const double VassalShare = 0.9;

    /// <summary>What the partner in a pact against you contributes.</summary>
    private const double PartnerShare = 0.6;

    /// <summary>From this many residents on, kingdoms fear your town and call up more people than usual, at most this many times as many.</summary>
    private const int LargeTown = 50;
    private const double MaxFear = 2;

    /// <summary>They do not consider more fighters necessary against your village.</summary>
    private const double PerVillager = 0.55;

    /// <summary>The lord gathers more people against rebels.</summary>
    private const double PerRebel = 0.65;

    private const int PreparationDays = 3;

    // Distances in tiles
    private const int Sight = 8;
    private const int MusterDistance = 18;
    private const int ArrivalRange = 5;
    private const int NearRoute = 12;
    private const int AtGoal = 2;

    private const int TicksBetweenFighters = 3;
    private const int WaitTicks = 20;

    /// <summary>When only this share is left, the army gives up.</summary>
    private const float GivesUpAt = 0.4f;

    /// <summary>If nobody opposes them for this long, your village is defeated.</summary>
    private const int SiegeTicks = 100;
    private const int MaxMusterTicks = GameDate.TicksPerDay / 2;
    private const int MaxAttackTicks = 3 * GameDate.TicksPerDay;

    // Consequences
    private const int LootDivisor = 3;
    private const float VictoryReputation = 8f;
    private const float DefeatReputation = -5f;
    private const float DefeatContentment = 15f;
    private const int PeaceDaysAfterVictory = 60;
    private const int PeaceDaysAfterDefeat = GameDate.DaysPerYear;

    /// <summary>Number of fighters a kingdom sends against your village.</summary>
    /// <param name="isPunishment">It is meant to put down a revolt against the lord.</param>
    public static int GetArmySize(GameState game, Kingdom kingdom, bool isPunishment = false) =>
        Math.Min(Contingents(game, kingdom).Sum(c => c.Count), Math.Clamp((int)Math.Ceiling(game.Villagers * (isPunishment ? PerRebel : PerVillager)), MinSize, MaxSize));

    /// <summary>Fighting strength of an army of this size, with the weapons of all villages involved.</summary>
    public static double GetStrength(GameState game, Kingdom kingdom, int size) =>
        size + Math.Min(size, Contingents(game, kingdom).Sum(c => Math.Min(c.Count, c.Village.Stock[Resource.Swords] + c.Village.Stock[Resource.Bows]))) * 0.5;

    /// <summary>Whether the kingdom cannot raise an army right now.</summary>
    public static bool IsTooWeak(GameState game, Kingdom kingdom) => Contingents(game, kingdom).Sum(c => c.Count) < MinSize;

    public static int DaysUntilArrival(GameState game, Kingdom kingdom) => PreparationDays + NeighborBehavior.GetTravelDays(game, game.FindNeighbor(kingdom.CapitalId)!);

    /// <summary>Estimated days until arrival, based on the remaining route once on the march.</summary>
    public static int GetDaysLeft(GameState game)
    {
        if (game.Invasion is not { State: InvasionState.Preparing or InvasionState.Marching } invasion || game.FindNeighbor(invasion.KingdomId) is not { } capital) return 0;
        int days = NeighborBehavior.GetTravelDays(game, capital);
        if (invasion.State == InvasionState.Preparing) return days + game.Date.DaysUntil(invasion.StartsTick);
        if (InvadersOf(game).FirstOrDefault(i => i.State == DefenderState.Standing) is not { } first) return 0;
        int passed = Enumerable.Range(0, invasion.Route.Count).MinBy(i => Fighting.Distance(invasion.Route[i], first.Tile));
        return Math.Max(1, (int)Math.Ceiling(days * (1 - (double)passed / invasion.Route.Count)));
    }

    /// <param name="isPunishment">The army is meant to put down a revolt against the lord.</param>
    public static void Prepare(GameState game, Kingdom kingdom, int size, bool isPunishment = false)
    {
        long starts = game.Date.Tick + PreparationDays * GameDate.TicksPerDay;
        // If there is not enough time before winter, it comes in spring.
        if (DaysUntilArrival(game, kingdom) >= CaravanBehavior.DaysUntilWinter(game.Date)) starts = (game.Date.Tick / GameDate.TicksPerYear + 1) * GameDate.TicksPerYear;
        game.Invasion = new Invasion { KingdomId = kingdom.CapitalId, Size = size, StartsTick = starts, IsPunishment = isPunishment };
        game.AddNews(new InvasionAnnounced(game.FindNeighbor(kingdom.CapitalId)!.Name, size, GetDaysLeft(game)));
    }

    /// <summary>Once per tick: departure, arrival and outcome of the attack.</summary>
    public static void Update(GameState game)
    {
        if (game.Invasion is not { } invasion) return;
        Kingdom? kingdom = game.FindKingdom(invasion.KingdomId);
        if (invasion.State == InvasionState.Preparing)
        {
            if (kingdom is null) game.Invasion = null;
            else if (game.Date.Tick >= invasion.StartsTick) SetOff(game, kingdom, invasion);
            return;
        }
        if (invasion.State == InvasionState.Returning)
        {
            if (!InvadersOf(game).Any()) game.Invasion = null;
            return;
        }

        List<Defender> standing = InvadersOf(game).Where(i => i.State == DefenderState.Standing).ToList();
        if (kingdom is null || standing.Count <= invasion.Size * GivesUpAt) Repel(game, kingdom, invasion);
        else if (invasion.State == InvasionState.Marching)
        {
            // They do not wait for stragglers forever.
            int here = standing.Count(i => i is { NextTile: null, TargetId: 0 } && Fighting.Distance(i.Tile, invasion.Route[^1]) <= ArrivalRange);
            if (here * 2 >= standing.Count) invasion.SiegeTicks++;
            if (here < standing.Count && invasion.SiegeTicks < MaxMusterTicks) return;
            invasion.State = InvasionState.Attacking;
            invasion.SiegeTicks = 0;
            foreach (Defender invader in standing) invader.WaitTicks = 0;
            game.AddNews(new InvasionArrived(game.FindNeighbor(invasion.KingdomId)!.Name, standing.Count));
        }
        else
        {
            List<TilePos> goals = Goals(game);
            bool isUnopposed = standing.TrueForAll(i => i.TargetId == 0) && standing.Exists(i => IsAtGoal(goals, i.Tile));
            invasion.SiegeTicks = isUnopposed ? invasion.SiegeTicks + 1 : 0;
            if (invasion.SiegeTicks >= SiegeTicks) Sack(game, kingdom, invasion, standing.Count);
            else if (++invasion.AttackTicks > MaxAttackTicks) Repel(game, kingdom, invasion);
        }
    }

    public static void Advance(GameState game, Defender invader)
    {
        if (invader.State == DefenderState.Down) return;
        if (invader.State == DefenderState.Standing && FindTarget(game, invader) is { } target)
        {
            invader.TargetId = target.Id;
            if (Fighting.Pursue(game, invader, target, BattleBehavior.GetAttack(invader))) return;
        }
        invader.TargetId = 0;
        if (invader.NextTile is not null)
        {
            if (Movement.Advance(invader) && invader.NextTile is not null) Movement.BeginStep(game.Map, invader);
        }
        else if (invader.WaitTicks > 0) invader.WaitTicks--;
        else if (game.Invasion is not { } invasion) GoInside(game, invader);
        else if (invader.State == DefenderState.Fleeing) WalkHome(game, invasion, invader);
        else if (invasion.State == InvasionState.Marching) March(game, invasion, invader);
        else
        {
            List<TilePos> goals = Goals(game);
            if (IsAtGoal(goals, invader.Tile) || !Movement.TryStart(game, invader, goals) || invader.NextTile is null) invader.WaitTicks = WaitTicks;
        }
    }

    /// <summary>A fighter of the army gives up and runs home.</summary>
    public static void RunHome(Defender invader)
    {
        invader.State = DefenderState.Fleeing;
        invader.TargetId = 0;
        invader.WaitTicks = 0;
        Movement.KeepOnlyCurrentStep(invader);
    }

    /// <summary>The village no longer belongs to the kingdom. Its people turn back.</summary>
    public static void Recall(GameState game, Neighbor village)
    {
        foreach (Defender invader in InvadersOf(game).Where(i => i.NeighborId == village.Id && i.State == DefenderState.Standing)) RunHome(invader);
    }

    public static IEnumerable<Defender> InvadersOf(GameState game) => game.Defenders.Where(d => d.IsInvader);

    private static void SetOff(GameState game, Kingdom kingdom, Invasion invasion)
    {
        Neighbor capital = game.FindNeighbor(kingdom.CapitalId)!;
        List<(Neighbor Village, int Count)> contingents = Contingents(game, kingdom).ToList();
        List<TilePos>? route = null;
        if (contingents.Sum(c => c.Count) >= MinSize && !game.IsLost) route = FindRoute(game, capital);
        if (route is null)
        {
            // It has run out of people in the meantime.
            game.Invasion = null;
            KingdomBehavior.MakePeace(game, kingdom, PreparationDays);
            game.AddNews(new InvasionCalledOff(capital.Name));
            return;
        }

        invasion.Route = route;
        invasion.State = InvasionState.Marching;
        List<TilePos> places = capital.Square.Where(t => game.Map.IsWalkable(t) && game.IsOnMainland(t)).DefaultIfEmpty(route[0]).ToList();
        int slot = 0;
        foreach ((Neighbor village, int count) in contingents)
        {
            for (int i = 0; i < count && slot < invasion.Size; i++)
            {
                Weapon weapon = village.Stock.TryTake(new Goods(Resource.Swords, 1)) ? Weapon.Sword : village.Stock.TryTake(new Goods(Resource.Bows, 1)) ? Weapon.Bow : Weapon.None;
                game.AddDefender(new Defender
                {
                    Id = game.NextAnimalId++,
                    NeighborId = village.Id,
                    IsInvader = true,
                    Tile = places[slot % places.Count],
                    Weapon = weapon,
                    Look = game.Random.Next(BattleBehavior.Looks),
                    IsFemale = game.Random.Next(2) == 0,
                    WaitTicks = slot++ * TicksBetweenFighters,
                });
            }
        }
        invasion.Size = slot;
        game.AddNews(new InvasionStarted(capital.Name, slot, NeighborBehavior.GetTravelDays(game, capital)));
        AllianceBehavior.SendHelp(game, slot);
    }

    /// <summary>The first ones walk all the way, the others stay a few tiles behind.</summary>
    private static void March(GameState game, Invasion invasion, Defender invader)
    {
        int last = invasion.Route.Count - 1, goal = Math.Max(0, last - invader.Id % ArrivalRange);
        if (Fighting.Distance(invader.Tile, invasion.Route[last]) <= ArrivalRange) invader.WaitTicks = WaitTicks;
        else RouteWalk.GoOn(game, invader, invasion.Route, goal, NearRoute, () => [invasion.Route[goal]]);
    }

    private static void WalkHome(GameState game, Invasion invasion, Defender invader)
    {
        if (invasion.Route.Count == 0 || Fighting.Distance(invader.Tile, invasion.Route[0]) <= ArrivalRange) GoInside(game, invader);
        else RouteWalk.GoOn(game, invader, invasion.Route, 0, NearRoute, () => [invasion.Route[0]]);
    }

    private static void GoInside(GameState game, Defender invader)
    {
        game.RemoveDefender(invader);
        Neighbor village = game.FindNeighbor(invader.NeighborId)!;
        if (BattleBehavior.WeaponOf(invader) is { } weapon) village.Stock[weapon]++;
        if (invader.Health < Fighting.WoundedBelow) village.WoundedFighters++;
    }

    /// <summary>Anyone lying wounded on the ground is now your captive.</summary>
    private static void Repel(GameState game, Kingdom? kingdom, Invasion invasion)
    {
        string name = game.FindNeighbor(invasion.KingdomId)!.Name;
        int captives = 0;
        foreach (Defender invader in InvadersOf(game).ToList())
        {
            if (invader.State == DefenderState.Standing) RunHome(invader);
            else if (invader.State == DefenderState.Down)
            {
                captives++;
                game.RemoveDefender(invader);
                Neighbor home = game.FindNeighbor(invader.NeighborId)!;
                home.Residents = Math.Max(0, home.Residents - 1);
                CaptiveBehavior.Take(game, null, home, invader);
            }
        }
        invasion.State = InvasionState.Returning;
        if (kingdom is null) return;
        KingdomBehavior.MakePeace(game, kingdom, PeaceDaysAfterVictory);
        KingdomBehavior.Humiliate(game, kingdom);
        kingdom.Payments = 0;
        kingdom.Delays = 0;
        game.ChangeReputation(VictoryReputation);
        game.AddNews(new InvasionRepelled(name, captives));
    }

    /// <summary>Your village is defeated. Everyone takes what they can carry, but never more than a share.</summary>
    private static void Sack(GameState game, Kingdom kingdom, Invasion invasion, int standing)
    {
        Neighbor capital = game.FindNeighbor(kingdom.CapitalId)!;
        var left = new Stock();
        var loot = new Stock();
        foreach (Goods goods in game.Stock.Contents) left.Add(goods with { Amount = goods.Amount / LootDivisor });
        for (int i = standing; i > 0 && BanditBehavior.PickLoot(left) is { Amount: > 0 } load; i--)
        {
            left.TryTake(load);
            loot.Add(load);
        }
        foreach (Goods goods in loot.Contents)
        {
            game.Stock.TryTake(goods);
            capital.Stock.Add(goods);
        }
        foreach (Defender invader in InvadersOf(game).ToList())
        {
            // They take their wounded with them.
            if (invader.State != DefenderState.Fleeing) RunHome(invader);
        }
        invasion.State = InvasionState.Returning;
        KingdomBehavior.MakePeace(game, kingdom, PeaceDaysAfterDefeat);
        kingdom.Delays = 0;
        game.ChangeReputation(DefeatReputation);
        foreach (Resident resident in game.Residents) resident.Contentment = Needs.Clamp(resident.Contentment - DefeatContentment);
        game.AddNews(new VillageSacked(capital.Name, loot.Contents));
        LordBehavior.Bind(game, kingdom, invasion.IsPunishment ? TributeLevel.High : TributeLevel.Medium);
    }

    /// <summary>Like raiders they only attack the armed and those who fight. Anyone lying on the ground is spared.</summary>
    private static Resident? FindTarget(GameState game, Defender invader)
    {
        Resident? best = null;
        int bestDistance = Sight + 1;
        foreach (Resident resident in game.Residents)
        {
            int distance = Fighting.Distance(resident.Tile, invader.Tile);
            if (distance >= bestDistance || resident.Health <= 0 || resident.IsWounded || resident.IsTravelling) continue;
            bool isFighter = resident.Activity is Activity.Fighting or Activity.FollowingAttackOrder || game.FindSquad(resident.SquadId) is { Order: not SquadOrder.Retreat };
            if (!isFighter) continue;
            best = resident;
            bestDistance = distance;
        }
        return best;
    }

    /// <summary>How many people each village of the kingdom can spare, the capital first.</summary>
    private static IEnumerable<(Neighbor Village, int Count)> Contingents(GameState game, Kingdom kingdom)
    {
        Neighbor capital = game.FindNeighbor(kingdom.CapitalId)!;
        double fear = Math.Clamp(game.Villagers / (double)LargeTown, 1, MaxFear);
        yield return (capital, (int)(capital.Fighters * CapitalShare * fear));
        foreach (Neighbor vassal in game.VassalsOf(kingdom).Where(v => v.Fealty!.Bond.Unrest == Unrest.None && v.Battle is null)) yield return (vassal, (int)(vassal.Fighters * VassalShare * fear));
        if (AllianceBehavior.PartnerOf(game, kingdom) is { } partner && game.FindNeighbor(partner.CapitalId)! is var other) yield return (other, (int)(other.Fighters * PartnerShare * fear));
    }

    private static List<TilePos>? FindRoute(GameState game, Neighbor capital)
    {
        List<TilePos> goals = Goals(game);
        TilePos start = capital.Square.FirstOrDefault(t => game.Map.IsWalkable(t) && game.IsOnMainland(t), capital.Center);
        if (goals.Count == 0 || game.Pathfinder.FindPath(start, goals) is not { Count: > 0 } path) return null;
        return [start, .. path.TakeWhile(t => Fighting.Distance(t, path[^1]) > MusterDistance)];
    }

    private static bool IsAtGoal(List<TilePos> goals, TilePos tile) => goals.Exists(g => Fighting.Distance(g, tile) <= AtGoal);

    /// <summary>They want your supplies, or go for the fire if need be.</summary>
    private static List<TilePos> Goals(GameState game)
    {
        List<TilePos> doors = game.Map.Structures.Where(s => s.Kind == StructureKind.Storage && s.IsBuilt).SelectMany(s => s.AccessTiles).Where(game.Map.IsWalkable).ToList();
        return doors.Count > 0 ? doors : game.Map.Structures.Where(s => s.Kind == StructureKind.Campfire).SelectMany(s => s.AccessTiles).Where(game.Map.IsWalkable).ToList();
    }
}
