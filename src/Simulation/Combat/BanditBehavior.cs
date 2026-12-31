using Crownless.Simulation.Economy;
using Crownless.Simulation.People;
using Crownless.Simulation.Recruiting;
using Crownless.Simulation.Time;
using Crownless.Simulation.World;

namespace Crownless.Simulation.Combat;

/// <summary>Makes bandits pitch a camp, demand tribute, plunder the village and defend themselves.</summary>
internal static class BanditBehavior
{
    /// <summary>Within this distance of the camp no trees grow and nothing can be built.</summary>
    public const int Clearing = 2;

    // Camp
    public const int FirstYear = 2;
    private const int CampPercentPerDay = 15;
    private const int MinCampDistance = 38;
    private const int MaxCampDistance = 54;
    private const int CampDistanceToHouses = 20;
    private const int PlaceAttempts = 60;
    private const int NewBanditPercentPerDay = 80;
    private const int EmptyDaysUntilGone = 10;
    private const int MinDaysWithoutCamp = 30;
    private const int MaxDaysWithoutCamp = 45;
    private const int Looks = 64;
    private static readonly Goods[] StartingLoot = [new(Resource.Swords, 2), new(Resource.Iron, 10), new(Resource.Meat, 10), new(Resource.Gold, 15)];

    // Raid
    private const int MinRaid = 2;
    private const int MaxRaid = 30;
    private const int RaidersPerYear = 1;
    private const int RaidersPerTenResidents = 3;
    private const int GoodsPerRaider = 200;
    private const int MinDaysBetweenRaids = 8;
    private const int MaxDaysBetweenRaids = 14;
    private const int WarningDays = 2;
    private const int NotWorthIt = 40;
    private const float FitForRaid = 0.6f;
    private const int SearchDuration = 60;
    private const int BulkPerBandit = 20;
    private const int ValuablesPerBandit = 4;

    // Negotiation
    private const float BaseShare = 0.3f;
    private const float ShareGrowth = 0.15f;
    private const float MaxShare = 0.8f;
    private const float TributeReputation = -2f;
    private const float MinRecruitReputation = GameState.BanditRecruitReputation;
    private const int RecruitBase = 10;
    private const int RecruitPerCharisma = 4;
    private const int MaxRecruitChance = 90;
    private const int MaxRecruits = 2;
    private const int AngryRaidTicks = GameDate.TicksPerDay / 2;

    // Combat, distances in tiles
    private const int Sight = 6;
    public const int Territory = 10;
    private const int GuardRoam = 3;
    private const int ConquestRange = 3;
    private const int GuardedRange = 8;
    private const float FleesBelow = 0.15f;
    private const int GivesUpPercent = 50;
    private const float HealingPerTick = 0.05f;
    private const float VictoryReputation = 8f;
    private const int MinExit = 34;
    private const int MaxExit = 54;

    public static void StartDay(GameState game)
    {
        if (game.Date.Year < FirstYear) return;
        if (game.Camp is null)
        {
            if (game.Date.Tick >= game.NextCampTick && game.Random.Next(100) < CampPercentPerDay) PitchCamp(game);
            return;
        }
        StartDayAtCamp(game);
    }

    internal static void StartDayAtCamp(GameState game)
    {
        if (game.Camp is not { } camp) return;
        if (!CampBandits(game).Any())
        {
            if (++camp.EmptyDays >= EmptyDaysUntilGone) RemoveCamp(game);
            return;
        }
        camp.EmptyDays = 0;
        if (!camp.IsRaiding && CampBandits(game).Count() <= GetRaidSize(game) && game.Random.Next(100) < NewBanditPercentPerDay) AddBandit(game, camp);
    }

    /// <summary>Once per tick: send messengers, set out on raids and check whether the camp has fallen.</summary>
    public static void Update(GameState game)
    {
        if (game.Camp is not { } camp) return;
        if (IsConquered(game, camp))
        {
            Conquer(game, camp);
            return;
        }
        if (camp.IsRaiding)
        {
            if (game.Bandits.All(b => b.State != BanditState.Raiding)) EndRaid(game, camp);
        }
        else if (game.Date.Tick >= camp.NextRaidTick) StartRaid(game, camp);
        else if (!camp.IsDemanding && game.Date.Tick == camp.NextRaidTick - WarningDays * GameDate.TicksPerDay) MakeDemand(game, camp);
    }

    public static void Advance(GameState game, Bandit bandit)
    {
        if (bandit.CaravanId != 0)
        {
            AmbushBehavior.Advance(game, bandit);
            return;
        }
        if (bandit.State == BanditState.Guarding) bandit.Health = Math.Min(bandit.MaxHealth, bandit.Health + HealingPerTick);
        if (FindTarget(game, bandit) is { } target)
        {
            bandit.TargetId = target.Id;
            if (Fighting.Pursue(game, bandit, target, Bandit.Club)) return;
        }
        bandit.TargetId = 0;
        if (bandit.NextTile is not null)
        {
            if (Movement.Advance(bandit) && bandit.NextTile is not null) Movement.BeginStep(game.Map, bandit);
            return;
        }
        if (bandit.WaitTicks > 0)
        {
            bandit.WaitTicks--;
            return;
        }

        if (game.Camp is not { } camp) game.RemoveBandit(bandit);
        else if (bandit.State == BanditState.Raiding) Plunder(game, camp, bandit);
        else if (bandit.State == BanditState.Guarding) Patrol(game, camp, bandit);
        else GoHome(game, camp, bandit);
    }

    public static void TakeHit(GameState game, Creature attacker, Bandit bandit)
    {
        if (bandit.TargetId == 0) bandit.TargetId = attacker.Id;
        if (bandit.Health > 0)
        {
            if (bandit.Health < bandit.MaxHealth * FleesBelow) Flee(game, bandit);
            return;
        }

        game.RemoveBandit(bandit);
        if (attacker is Resident killer) game.AddNews(new BanditKilled(killer.Name));
        if (bandit.CaravanId != 0)
        {
            AmbushBehavior.Lose(game, bandit);
            return;
        }
        // Stolen goods return to the village.
        if (bandit.Carrying is { } goods) game.Stock.Add(goods);
        if (game.Camp is not { IsRaiding: true } camp) return;
        List<Bandit> raiders = game.Bandits.Where(b => b.State == BanditState.Raiding).ToList();
        if (raiders.Count * 3 >= camp.RaidSize) return;
        foreach (Bandit raider in raiders) Flee(game, raider);
    }

    /// <summary>The camp guard closest to a tile.</summary>
    public static Bandit? FindGuard(GameState game, BanditCamp camp, TilePos from) => game.Bandits
        .Where(b => IsGuarding(camp, b))
        .MinBy(b => (Fighting.Distance(b.Tile, from), b.Id));

    public static bool TryPay(GameState game)
    {
        if (!game.CanPayBandits) return false;
        BanditCamp camp = game.Camp!;
        foreach (Goods goods in camp.Demand)
        {
            game.Stock[goods.Resource] -= goods.Amount;
            camp.Loot.Add(goods);
        }
        camp.Payments++;
        game.ChangeReputation(TributeReputation);
        ScheduleRaid(game, camp, MinDaysBetweenRaids, MaxDaysBetweenRaids);
        return true;
    }

    public static int GetRecruitChance(GameState game)
    {
        if (game.Camp is not { IsDemanding: true, HasRefused: false } || game.Leader is not { } leader || game.Reputation < MinRecruitReputation) return 0;
        return Math.Min(MaxRecruitChance, RecruitBase + RecruitPerCharisma * leader.Charisma + (int)(game.Reputation - MinRecruitReputation));
    }

    public static bool TryRecruit(GameState game)
    {
        int chance = GetRecruitChance(game);
        if (chance == 0) return false;
        BanditCamp camp = game.Camp!;
        if (game.Random.Next(100) >= chance)
        {
            camp.HasRefused = true;
            camp.NextRaidTick = Math.Min(camp.NextRaidTick, game.Date.Tick + AngryRaidTicks);
            return false;
        }

        // Some move to the village, the rest scatter.
        int joining = Math.Min(MaxRecruits, CampBandits(game).Count());
        for (int i = 0; i < joining; i++)
        {
            Bandit bandit = CampBandits(game).Last();
            game.RemoveBandit(bandit);
            StartingVillage.AddResident(game, bandit.Tile);
            game.Chronicle.Recruited++;
        }
        RemoveCamp(game);
        return true;
    }

    /// <summary>The more residents and supplies, the more bandits come. They grow bolder every year.</summary>
    public static int GetRaidSize(GameState game)
    {
        int size = MinRaid + game.Residents.Count * RaidersPerTenResidents / 10 + game.Stock.Contents.Sum(g => g.Amount) / GoodsPerRaider + RaidersPerYear * (int)(game.Date.Year - FirstYear);
        // Your lord guards the roads, so fewer dare to come.
        if (game.Lord is not null) size = (int)Math.Ceiling(size * Realms.LordBehavior.RaidShare);
        return Math.Clamp(size, MinRaid, MaxRaid);
    }

    internal static void PitchCamp(GameState game)
    {
        for (int i = 0; i < PlaceAttempts; i++)
        {
            if (StrangerBehavior.FindPlace(game, MinCampDistance, MaxCampDistance) is not { } place || !IsSuitable(game, place)) continue;

            var camp = new BanditCamp { Position = place };
            foreach (TilePos tile in Around(camp)) game.Map.SetTree(tile.X, tile.Y, false);
            foreach (Goods goods in StartingLoot) camp.Loot.Add(goods);
            game.Camp = camp;
            ScheduleRaid(game, camp, MinDaysBetweenRaids, MaxDaysBetweenRaids);
            int size = GetRaidSize(game);
            for (int n = 0; n < size; n++) AddBandit(game, camp);
            game.AddNews(new CampPitched());
            return;
        }
    }

    private static bool IsSuitable(GameState game, TilePos place)
    {
        var camp = new BanditCamp { Position = place };
        return Around(camp).All(t => game.Map.IsWalkable(t) && game.IsOnMainland(t) && game.Map.GetDeposit(t) == Deposit.None)
            && game.Map.Structures.All(s => s.DistanceTo(place) >= CampDistanceToHouses)
            && game.Neighbors.All(n => n.DistanceTo(place) >= Neighbors.Neighbor.Radius + CampDistanceToHouses)
            && game.Settlers.All(s => Fighting.Distance(s.Center, place) >= Neighbors.Neighbor.Radius + CampDistanceToHouses)
            && game.Pathfinder.FindPath(camp.Door, StorageAccess(game)) is not null;
    }

    private static void AddBandit(GameState game, BanditCamp camp)
    {
        List<TilePos> places = Around(camp).Where(game.Map.IsWalkable).ToList();
        if (places.Count == 0) return;
        game.AddBandit(new Bandit { Id = game.NextAnimalId++, Tile = places[game.Random.Next(places.Count)], Look = game.Random.Next(Looks) });
    }

    /// <summary>Bandits stay in camp during winter and come in spring instead.</summary>
    private static void ScheduleRaid(GameState game, BanditCamp camp, int minDays, int maxDays)
    {
        long tick = game.Date.Tick + game.Random.Next(minDays, maxDays + 1) * GameDate.TicksPerDay;
        if (new GameDate(tick).Season == Season.Winter)
        {
            tick = (tick / GameDate.TicksPerYear + 1) * GameDate.TicksPerYear + game.Random.Next(WarningDays, MinDaysBetweenRaids) * GameDate.TicksPerDay;
        }
        camp.NextRaidTick = tick;
        camp.Demand = [];
        camp.HasRefused = false;
    }

    private static void MakeDemand(GameState game, BanditCamp camp)
    {
        if (!CampBandits(game).Any()) return;
        // Once you have paid, they want more the next time.
        float share = Math.Min(MaxShare, BaseShare + ShareGrowth * camp.Payments);
        List<Goods> demand =
        [
            new(Resource.Bread, (int)(game.Stock[Resource.Bread] * share)),
            new(Resource.Meat, (int)(game.Stock[Resource.Meat] * share)),
            new(Resource.Wood, (int)(game.Stock[Resource.Wood] * share)),
            new(Resource.Gold, (int)(game.Stock[Resource.Gold] * share)),
        ];
        camp.Demand = demand.Where(g => g.Amount > 0).ToList();
        if (!camp.IsDemanding) return;
        game.AddNews(new TributeDemanded(WarningDays));
        Realms.LordBehavior.SendGuards(game);
        Realms.AllianceBehavior.SendHelp(game, GetRaidSize(game));
    }

    private static void StartRaid(GameState game, BanditCamp camp)
    {
        List<Bandit> fit = game.Bandits.Where(b => b.State == BanditState.Guarding && b.Health >= b.MaxHealth * FitForRaid).ToList();
        // One stays behind on guard if there are enough of them.
        int available = fit.Count > MinRaid ? fit.Count - 1 : fit.Count;
        ScheduleRaid(game, camp, MinDaysBetweenRaids, MaxDaysBetweenRaids);
        bool isWorthIt = game.Stock.Contents.Sum(g => g.Amount) >= NotWorthIt;
        if (available == 0 || !isWorthIt) return;

        camp.RaidSize = Math.Min(available, GetRaidSize(game));
        foreach (Bandit raider in fit.Take(camp.RaidSize))
        {
            raider.State = BanditState.Raiding;
            raider.SearchTicks = 0;
            Movement.TryRedirect(game, raider, StorageAccess(game));
        }
        game.AddNews(new RaidStarted(camp.RaidSize));
    }

    private static void EndRaid(GameState game, BanditCamp camp)
    {
        game.AddNews(new RaidEnded(camp.Plundered.Contents));
        foreach (Goods goods in camp.Plundered.Contents) camp.Plundered[goods.Resource] = 0;
        camp.RaidSize = 0;
    }

    private static void Plunder(GameState game, BanditCamp camp, Bandit bandit)
    {
        List<TilePos> doors = StorageAccess(game);
        if (!doors.Exists(d => Fighting.Distance(d, bandit.Tile) <= 1))
        {
            // Those who cannot get there turn back.
            if (!Movement.TryStart(game, bandit, doors)) bandit.State = BanditState.Returning;
            return;
        }
        if (++bandit.SearchTicks < SearchDuration) return;

        if (PickLoot(game.Stock) is { } goods && game.Stock.TryTake(goods))
        {
            bandit.Carrying = goods;
            camp.Plundered.Add(goods);
        }
        bandit.State = BanditState.Returning;
        GoHome(game, camp, bandit);
    }

    /// <summary>Takes whatever is worth the most.</summary>
    internal static Goods? PickLoot(Stock stock) => stock.Contents
        .Select(g => g with { Amount = Math.Min(g.Amount, IsValuable(g.Resource) ? ValuablesPerBandit : BulkPerBandit) })
        .OrderByDescending(g => g.Amount * GetValue(g.Resource))
        .Cast<Goods?>()
        .FirstOrDefault();

    private static bool IsValuable(Resource resource) => resource is Resource.Tools or Resource.Swords or Resource.Bows or Resource.Clothes;

    private static float GetValue(Resource resource) => resource switch
    {
        Resource.Tools or Resource.Swords or Resource.Bows or Resource.Clothes => 8f,
        Resource.Gold => 3f,
        Resource.Salt => 2.5f,
        Resource.Bread or Resource.Meat or Resource.Iron => 2f,
        Resource.Coal => 1.5f,
        Resource.Stone => 0.5f,
        _ => 1f,
    };

    private static void Patrol(GameState game, BanditCamp camp, Bandit bandit)
    {
        var place = new TilePos(
            camp.Position.X + game.Random.Next(-GuardRoam, GuardRoam + BanditCamp.Size),
            camp.Position.Y + game.Random.Next(-GuardRoam, GuardRoam + BanditCamp.Size));
        if (game.Map.IsWalkable(place) && game.IsOnMainland(place)) Movement.TryStart(game, bandit, [place]);
        if (bandit.NextTile is null) bandit.WaitTicks = game.Random.Next(20, 80);
    }

    private static void GoHome(GameState game, BanditCamp camp, Bandit bandit)
    {
        if (camp.DistanceTo(bandit.Tile) <= 1)
        {
            // After a defeat some have had enough. The camp is then weakly manned for a few days.
            if (bandit.State == BanditState.Fleeing && game.Random.Next(100) < GivesUpPercent)
            {
                game.RemoveBandit(bandit);
                return;
            }
            if (bandit.Carrying is { } goods) camp.Loot.Add(goods);
            bandit.Carrying = null;
            bandit.State = BanditState.Guarding;
        }
        else if (!Movement.TryStart(game, bandit, [camp.Door])) game.RemoveBandit(bandit);
    }

    private static void Flee(GameState game, Bandit bandit)
    {
        if (bandit.State == BanditState.Fleeing) return;
        if (bandit.CaravanId != 0)
        {
            AmbushBehavior.Flee(game, bandit);
            return;
        }
        bandit.State = BanditState.Fleeing;
        bandit.TargetId = 0;
        bandit.WaitTicks = 0;
        if (game.Camp is not { } camp || !Movement.TryRedirect(game, bandit, [camp.Door])) LeaveForever(game, bandit);
    }

    private static void LeaveForever(GameState game, Bandit bandit)
    {
        bandit.State = BanditState.Fleeing;
        bandit.TargetId = 0;
        if (StrangerBehavior.FindPlace(game, MinExit, MaxExit) is not { } exit || !Movement.TryRedirect(game, bandit, [exit])) game.RemoveBandit(bandit);
    }

    /// <summary>Guards attack anyone who comes too close to the camp, raiders only attack the armed.</summary>
    private static Resident? FindTarget(GameState game, Bandit bandit)
    {
        if (bandit.State is not (BanditState.Guarding or BanditState.Raiding)) return null;
        Resident? best = null;
        int bestDistance = Sight + 1;
        foreach (Resident resident in game.Residents)
        {
            int distance = Fighting.Distance(resident.Tile, bandit.Tile);
            if (resident.Health <= 0 || resident.IsTravelling || resident.IsChild || distance >= bestDistance) continue;
            // Anyone lying on the ground is spared. Only a fight already started goes on until the victim escapes.
            bool isBeaten = resident.IsWounded && !(resident.Id == bandit.TargetId && distance <= 1);
            if (isBeaten || !IsProvoked(game, bandit, resident)) continue;
            best = resident;
            bestDistance = distance;
        }
        return best;
    }

    private static bool IsProvoked(GameState game, Bandit bandit, Resident resident)
    {
        if (bandit.State == BanditState.Guarding && game.Camp is { } camp) return camp.DistanceTo(resident.Tile) <= Territory;
        return resident.Activity is Activity.Fighting or Activity.FollowingAttackOrder
            || game.FindSquad(resident.SquadId) is { Order: not SquadOrder.Retreat };
    }

    /// <summary>Everyone who belongs to the camp, without the highwaymen.</summary>
    public static IEnumerable<Bandit> CampBandits(GameState game) => game.Bandits.Where(b => b.CaravanId == 0);

    private static bool IsGuarding(BanditCamp camp, Bandit bandit) =>
        bandit.State == BanditState.Guarding && camp.DistanceTo(bandit.Tile) <= GuardedRange;

    /// <summary>The camp falls when a fighter stands there and no guard is left.</summary>
    private static bool IsConquered(GameState game, BanditCamp camp) =>
        game.Residents.Any(r => (r.IsLeader || r.SquadId != 0) && !r.IsWounded && camp.DistanceTo(r.Tile) <= ConquestRange)
        && !game.Bandits.Any(b => IsGuarding(camp, b));

    private static void Conquer(GameState game, BanditCamp camp)
    {
        IReadOnlyList<Goods> loot = camp.Loot.Contents;
        foreach (Goods goods in loot) game.Stock.Add(goods);
        if (camp.IsRaiding) EndRaid(game, camp);
        RemoveCamp(game);
        game.ChangeReputation(VictoryReputation);
        game.AddNews(new CampDestroyed(loot));
    }

    private static void RemoveCamp(GameState game)
    {
        game.Camp = null;
        game.NextCampTick = game.Date.Tick + game.Random.Next(MinDaysWithoutCamp, MaxDaysWithoutCamp + 1) * GameDate.TicksPerDay;
        foreach (Bandit bandit in CampBandits(game).ToList()) LeaveForever(game, bandit);
    }

    private static List<TilePos> StorageAccess(GameState game) =>
        game.Map.Structures.Where(s => s.Kind == StructureKind.Storage && s.IsBuilt).SelectMany(s => s.AccessTiles).ToList();

    private static IEnumerable<TilePos> Around(BanditCamp camp) =>
        from y in Enumerable.Range(camp.Position.Y - Clearing, BanditCamp.Size + 2 * Clearing)
        from x in Enumerable.Range(camp.Position.X - Clearing, BanditCamp.Size + 2 * Clearing)
        select new TilePos(x, y);
}
