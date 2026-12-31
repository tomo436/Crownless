using Crownless.Simulation.Economy;
using Crownless.Simulation.People;
using Crownless.Simulation.Trade;
using Crownless.Simulation.World;

namespace Crownless.Simulation.Combat;

/// <summary>
/// Highwaymen lie in wait for caravans. Those who do not resist lose goods, but not their lives.
/// They belong to no camp and disappear again after the ambush.
/// </summary>
internal static class AmbushBehavior
{
    // Danger in percent per leg
    private const int BaseChance = 8;
    private const int ValuePerPercent = 10;
    private const int MaxValueChance = 15;
    private const int CampChance = 8;

    /// <summary>Only every other band dares to approach armed escorts.</summary>
    private const int EscortDivisor = 2;

    private const int MinSize = 2;
    private const int MaxSize = 8;
    private const int ValuePerBandit = 80;

    // Distances in tiles
    private const int SafeSteps = 30;
    private const int SpringRange = 2;
    private const int MinHiding = 6;
    private const int MaxHiding = 9;
    private const int MaxWayToRoute = 16;
    private const int Sight = 10;
    private const int ChaseRange = 10;
    private const int MinEscape = 14;
    private const int MaxEscape = 22;

    private const int PlaceAttempts = 30;
    private const int SearchDuration = 60;
    private const int Looks = 64;

    /// <summary>Danger of an ambush on one leg, in percent.</summary>
    public static int GetChance(GameState game, int value, int escorts)
    {
        if (game.Date.Year < BanditBehavior.FirstYear || value == 0) return 0;
        int chance = BaseChance + Math.Min(value / ValuePerPercent, MaxValueChance) + (game.Camp is null ? 0 : CampChance);
        return escorts > 0 ? chance / EscortDivisor : chance;
    }

    /// <summary>A rich load attracts more bandits, and they grow bolder every year.</summary>
    public static int GetSize(GameState game, int value) =>
        Math.Clamp(MinSize + (int)(game.Date.Year - BanditBehavior.FirstYear) + value / ValuePerBandit, MinSize, MaxSize);

    public static int GetValue(IEnumerable<Goods> cargo) =>
        cargo.Sum(g => g.Amount * (g.Resource == Resource.Gold ? 1 : Prices.GetBasePrice(g.Resource)));

    /// <summary>Decides at the start of each leg whether and where someone lies in wait.</summary>
    public static void Plan(GameState game, Caravan caravan, int escorts)
    {
        caravan.AmbushStep = 0;
        int chance = GetChance(game, GetValue(caravan.Cargo.Contents), escorts);
        if (chance == 0 || caravan.Route.Count <= 2 * SafeSteps || game.Random.Next(100) >= chance) return;
        caravan.AmbushStep = game.Random.Next(SafeSteps, caravan.Route.Count - SafeSteps);
    }

    /// <summary>Once per tick for every caravan on the road.</summary>
    /// <returns>True if an ambush ended during this tick.</returns>
    public static bool Update(GameState game, Caravan caravan, List<Resident> members)
    {
        if (caravan.IsUnderAttack) return !GoesOn(game, caravan, members);
        if (caravan.AmbushStep == 0) return false;
        TilePos spot = caravan.Route[caravan.AmbushStep];
        if (members.Exists(m => Fighting.Distance(m.Tile, spot) <= SpringRange)) Spring(game, caravan, members, spot);
        return false;
    }

    public static void Advance(GameState game, Bandit bandit)
    {
        Caravan? caravan = game.FindCaravan(bandit.CaravanId);
        if (bandit.State == BanditState.Ambushing)
        {
            if (caravan is not { IsUnderAttack: true })
            {
                Escape(game, bandit);
                return;
            }
            if (FindTarget(game, bandit) is { } target)
            {
                bandit.TargetId = target.Id;
                if (Fighting.Pursue(game, bandit, target, Bandit.Club)) return;
            }
        }
        bandit.TargetId = 0;
        if (bandit.NextTile is not null)
        {
            if (Movement.Advance(bandit) && bandit.NextTile is not null) Movement.BeginStep(game.Map, bandit);
        }
        else if (bandit.State == BanditState.Ambushing) Rob(game, caravan!, bandit);
        else Vanish(game, bandit);
    }

    /// <summary>When wounded or disheartened, the bandit drops the loot and runs.</summary>
    public static void Flee(GameState game, Bandit bandit)
    {
        ReturnLoot(game, bandit);
        Escape(game, bandit);
    }

    /// <summary>One of the highwaymen has fallen. If too few are left, all of them give up.</summary>
    public static void Lose(GameState game, Bandit fallen)
    {
        ReturnLoot(game, fallen);
        if (game.FindCaravan(fallen.CaravanId) is not { } caravan) return;
        List<Bandit> left = game.Bandits.Where(b => b.CaravanId == caravan.Id && b.State == BanditState.Ambushing).ToList();
        if (left.Count * 3 >= caravan.AmbushSize) return;
        foreach (Bandit bandit in left) Flee(game, bandit);
    }

    private static void Spring(GameState game, Caravan caravan, List<Resident> members, TilePos spot)
    {
        caravan.AmbushStep = 0;
        if (FindHiding(game, members, spot) is not { } hiding) return;

        List<TilePos> places = Around(hiding, 2).Where(t => IsOpen(game, t)).ToList();
        caravan.AmbushSize = GetSize(game, GetValue(caravan.Cargo.Contents));
        for (int i = 0; i < caravan.AmbushSize; i++)
        {
            game.AddBandit(new Bandit
            {
                Id = game.NextAnimalId++,
                Tile = places[game.Random.Next(places.Count)],
                Look = game.Random.Next(Looks),
                State = BanditState.Ambushing,
                CaravanId = caravan.Id,
            });
        }
        foreach (Resident member in members) Movement.KeepOnlyCurrentStep(member);
        game.AddNews(new CaravanAmbushed(game.FindNeighbor(caravan.Plan.NeighborId)!.Name, caravan.AmbushSize));
    }

    private static TilePos? FindHiding(GameState game, List<Resident> members, TilePos spot)
    {
        for (int i = 0; i < PlaceAttempts; i++)
        {
            var tile = new TilePos(spot.X + game.Random.Next(-MaxHiding, MaxHiding + 1), spot.Y + game.Random.Next(-MaxHiding, MaxHiding + 1));
            if (!IsOpen(game, tile) || members.Exists(m => Fighting.Distance(m.Tile, tile) < MinHiding)) continue;
            // Not on the far bank and not behind the next mountain.
            if (game.Pathfinder.FindPath(tile, [spot]) is { Count: <= MaxWayToRoute }) return tile;
        }
        return null;
    }

    /// <summary>The ambush lasts as long as someone attacks or the escorts can still catch a thief.</summary>
    private static bool GoesOn(GameState game, Caravan caravan, List<Resident> members)
    {
        List<Resident> fighters = members.Where(m => IsFighter(game, m)).ToList();
        return game.Bandits.Any(b => b.CaravanId == caravan.Id && (b.State == BanditState.Ambushing
            || (b.State == BanditState.Returning && fighters.Exists(f => Fighting.Distance(f.Tile, b.Tile) <= ChaseRange))));
    }

    private static bool IsFighter(GameState game, Resident resident) => game.FindSquad(resident.SquadId) is { IsRouted: false };

    /// <summary>Only those who resist are attacked. Anyone lying on the ground is spared.</summary>
    private static Resident? FindTarget(GameState game, Bandit bandit)
    {
        Resident? best = null;
        int bestDistance = Sight + 1;
        foreach (Resident resident in game.Residents)
        {
            int distance = Fighting.Distance(resident.Tile, bandit.Tile);
            if (resident.Health <= 0 || distance >= bestDistance) continue;
            if (resident.IsWounded && !(resident.Id == bandit.TargetId && distance <= 1)) continue;
            bool isOpponent = resident.CaravanId == bandit.CaravanId
                ? IsFighter(game, resident)
                : !resident.IsTravelling && resident.Activity is Activity.Fighting or Activity.FollowingAttackOrder;
            if (!isOpponent) continue;
            best = resident;
            bestDistance = distance;
        }
        return best;
    }

    /// <summary>Walks to the nearest donkey and searches its load.</summary>
    private static void Rob(GameState game, Caravan caravan, Bandit bandit)
    {
        Resident? carrier = CaravanBehavior.MembersOf(game, caravan).MinBy(m => (m.IsEscort, Fighting.Distance(m.Tile, bandit.Tile), m.Id));
        if (carrier is null || caravan.Cargo.Contents.Count == 0)
        {
            Escape(game, bandit);
            return;
        }
        if (Fighting.Distance(carrier.Tile, bandit.Tile) > 1)
        {
            if (!Movement.TryStart(game, bandit, Around(carrier.Tile, 1).ToList())) Escape(game, bandit);
            return;
        }
        if (++bandit.SearchTicks < SearchDuration) return;

        if (BanditBehavior.PickLoot(caravan.Cargo) is { } goods && caravan.Cargo.TryTake(goods))
        {
            bandit.Carrying = goods;
            caravan.Stolen.Add(goods);
        }
        Escape(game, bandit);
    }

    private static void ReturnLoot(GameState game, Bandit bandit)
    {
        if (bandit.Carrying is not { } goods) return;
        bandit.Carrying = null;
        if (game.FindCaravan(bandit.CaravanId) is { IsUnderAttack: true } caravan)
        {
            caravan.Cargo.Add(goods);
            caravan.Stolen[goods.Resource] = Math.Max(0, caravan.Stolen[goods.Resource] - goods.Amount);
        }
        else game.Stock.Add(goods);
    }

    /// <summary>Runs some distance away. A bandit carrying loot can still be caught.</summary>
    private static void Escape(GameState game, Bandit bandit)
    {
        bandit.State = bandit.Carrying is null ? BanditState.Fleeing : BanditState.Returning;
        bandit.TargetId = 0;
        bandit.WaitTicks = 0;
        for (int i = 0; i < PlaceAttempts; i++)
        {
            var exit = new TilePos(bandit.Tile.X + game.Random.Next(-MaxEscape, MaxEscape + 1), bandit.Tile.Y + game.Random.Next(-MaxEscape, MaxEscape + 1));
            if (Fighting.Distance(exit, bandit.Tile) >= MinEscape && IsOpen(game, exit) && Movement.TryRedirect(game, bandit, [exit])) return;
        }
        Vanish(game, bandit);
    }

    /// <summary>The loot ends up in the bandit camp, if there is one, where it can be recovered.</summary>
    private static void Vanish(GameState game, Bandit bandit)
    {
        if (bandit.Carrying is { } goods) game.Camp?.Loot.Add(goods);
        game.RemoveBandit(bandit);
    }

    private static bool IsOpen(GameState game, TilePos tile) => game.Map.Contains(tile) && game.Map.IsWalkable(tile) && game.IsOnMainland(tile);

    private static IEnumerable<TilePos> Around(TilePos center, int radius) =>
        from y in Enumerable.Range(center.Y - radius, 2 * radius + 1)
        from x in Enumerable.Range(center.X - radius, 2 * radius + 1)
        select new TilePos(x, y);
}
