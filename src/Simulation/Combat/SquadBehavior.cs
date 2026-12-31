using Crownless.Simulation.People;
using Crownless.Simulation.World;

namespace Crownless.Simulation.Combat;

/// <summary>Calls up the militia, passes on orders and makes squads fight, march and flee.</summary>
internal static class SquadBehavior
{
    // Distances in tiles.
    private const int GuardRange = 7;
    private const int SelfDefenseRange = 3;
    private const int NextTargetRange = 10;
    private const int CampRange = 14;
    private const int GatherRange = 26;
    private const int MaxGap = 4;
    private const int LetsGoRange = 2;
    private const int EnemyNearRange = 8;
    private const int LeaderRange = 8;
    private const int MaxPostDistance = 6;
    private const int EscortRange = 12;

    private const int GuardTicks = 50;

    // Morale
    private const float BaseMorale = 60f;
    private const float BraveBonus = 20f;
    private const float DisciplineBonus = 15f;
    private const float PaidBonus = 10f;
    private const float MoralePerLeadership = 3f;
    private const float RecoveryPerTick = 0.05f;
    private const float RoutsBelow = 25f;
    private const float RalliesAbove = 40f;

    /// <summary>When a squad loses someone, this shock is spread over all members.</summary>
    private const float LossShock = 100f;
    private const float LeaderShockFactor = 0.6f;
    private const float LeaderDeathShock = 30f;

    /// <summary>Calls everyone able to fight and fills squads with them.</summary>
    /// <returns>Number of newly called up residents.</returns>
    public static int CallMilitia(GameState game)
    {
        List<Resident> called = game.Residents
            .Where(r => r is { IsLeader: false, IsWounded: false, SquadId: 0, CaravanId: 0, CampaignId: 0, Soldier: SoldierKind.None, IsLevy: false } && r.Health >= Fighting.WoundedBelow)
            .ToList();
        var changed = new HashSet<Squad>();
        foreach (Resident resident in called)
        {
            Squad squad = FindOpenSquad(game, isProfessional: false) ?? CreateSquad(game, FindRefuge(game), isProfessional: false);
            if (Defense.IsHunter(game, resident)) resident.Weapon = Weapon.Bow;
            resident.EmployerId = null;
            ResidentBehavior.Release(resident);
            resident.SquadId = squad.Id;
            changed.Add(squad);
        }
        foreach (Squad squad in changed)
        {
            squad.Morale = Math.Max(squad.Morale, GetRestingMorale(game, squad));
            AssignPosts(game, squad);
        }
        return called.Count;
    }

    /// <summary>Puts a soldier into a squad, if need be into a new one in front of their barracks.</summary>
    public static void JoinSoldiers(GameState game, Resident soldier, Structure barracks)
    {
        Squad squad = FindOpenSquad(game, isProfessional: true)
            ?? CreateSquad(game, barracks.AccessTiles.FirstOrDefault(game.Map.IsWalkable, FindRefuge(game)), isProfessional: true);
        bool isNew = !MembersOf(game, squad).Any();
        ResidentBehavior.Release(soldier);
        soldier.SquadId = squad.Id;
        if (isNew) squad.Morale = GetRestingMorale(game, squad);
        AssignPosts(game, squad);
    }

    /// <summary>Puts someone sent by a vassal together with the others from their village.</summary>
    public static void JoinLevy(GameState game, Resident levy)
    {
        Squad? open = game.Squads.FirstOrDefault(s => s.VassalId == levy.LevyOf && s is { IsRouted: false, IsAway: false } && MembersOf(game, s).Count() < Squad.MaxMembers);
        Squad squad = open ?? CreateSquad(game, FindRefuge(game), isProfessional: false, levy.LevyOf);
        ResidentBehavior.Release(levy);
        levy.SquadId = squad.Id;
        if (open is null) squad.Morale = GetRestingMorale(game, squad);
        AssignPosts(game, squad);
    }

    /// <summary>Anyone who recovered with the stationed squad serves there again.</summary>
    public static void RejoinGarrison(GameState game, Resident recovered)
    {
        Squad? squad = game.Squads.FirstOrDefault(s => s.CampaignId == recovered.CampaignId && !s.IsRouted
            && s.IsProfessional == recovered.IsTrainedSoldier && s.VassalId == recovered.LevyOf && MembersOf(game, s).Count() < Squad.MaxMembers);
        if (squad is null) return;
        ResidentBehavior.Release(recovered);
        recovered.SquadId = squad.Id;
        AssignPosts(game, squad);
    }

    public static void Dismiss(GameState game, Squad squad)
    {
        if (squad.IsProfessional) throw new ArgumentException("Professional soldiers stay in service.", nameof(squad));
        if (squad.IsAway) return;
        if (squad.IsLevy)
        {
            Realms.LevyBehavior.Dismiss(game, squad);
            return;
        }
        foreach (Resident member in MembersOf(game, squad).ToList()) Remove(member);
        game.RemoveSquad(squad);
    }

    /// <summary>Discharges an individual, for example because they are wounded or become leader.</summary>
    public static void Remove(Resident member)
    {
        member.SquadId = 0;
        if (member is { Soldier: SoldierKind.None, IsLevy: false }) member.Weapon = Weapon.None;
        ResidentBehavior.Release(member);
    }

    public static OrderResult MoveTo(GameState game, Squad squad, TilePos tile)
    {
        if (IsOutOfReach(game, squad)) return OrderResult.Travelling;
        if (squad.IsRouted) return OrderResult.Routed;
        if (game.Map.FindStructureAt(tile) is { } structure) tile = structure.AccessTiles.First();
        Resident? first = MembersOf(game, squad).FirstOrDefault();
        if (IsTooFar(game, squad, tile)) return OrderResult.TooFar;
        if (first is null || !game.Map.Contains(tile) || game.Pathfinder.FindPath(first.Tile, [tile]) is null) return OrderResult.Unreachable;

        SetOrder(game, squad, SquadOrder.Hold, tile);
        return OrderResult.Ok;
    }

    public static OrderResult Attack(GameState game, Squad squad, Enemy target)
    {
        if (IsOutOfReach(game, squad)) return OrderResult.Travelling;
        if (squad.IsRouted) return OrderResult.Routed;
        if (IsTooFar(game, squad, target.Tile)) return OrderResult.TooFar;
        SetOrder(game, squad, SquadOrder.Attack, target.Tile, target.Id);
        return OrderResult.Ok;
    }

    /// <summary>Attacks the nearest guard. If there is none, the squad moves into the camp.</summary>
    public static OrderResult AttackCamp(GameState game, Squad squad, BanditCamp camp) =>
        BanditBehavior.FindGuard(game, camp, FindCenter(game, squad)) is { } guard ? Attack(game, squad, guard) : MoveTo(game, squad, camp.Door);

    /// <summary>Stops wherever the squad is right now.</summary>
    public static OrderResult Hold(GameState game, Squad squad)
    {
        if (IsOutOfReach(game, squad)) return OrderResult.Travelling;
        if (squad.IsRouted) return OrderResult.Routed;
        SetOrder(game, squad, SquadOrder.Hold, FindCenter(game, squad));
        return OrderResult.Ok;
    }

    public static void Retreat(GameState game, Squad squad)
    {
        if (!IsOutOfReach(game, squad)) SetOrder(game, squad, SquadOrder.Retreat, game.FindCampaign(squad.CampaignId)?.CampSite ?? FindRefuge(game));
    }

    /// <summary>Once per tick: morale, targets and empty squads.</summary>
    public static void Update(GameState game, Squad squad)
    {
        List<Resident> members = MembersOf(game, squad).ToList();
        if (members.Count == 0)
        {
            game.RemoveSquad(squad);
            return;
        }

        bool isEnemyNear = game.Enemies.Any(a => a.IsHunting && members.Any(m => Fighting.Distance(m.Tile, a.Tile) <= EnemyNearRange));
        if (!isEnemyNear)
        {
            float rest = GetRestingMorale(game, squad);
            squad.Morale += Math.Clamp(rest - squad.Morale, -RecoveryPerTick, RecoveryPerTick);
        }
        if (squad.IsRouted) squad.IsRouted = squad.Morale < RalliesAbove;
        else if (squad.Morale < RoutsBelow)
        {
            squad.IsRouted = true;
            Retreat(game, squad);
            game.AddNews(new SquadRouted(squad.Id, squad.IsProfessional, squad.IsEscorting));
        }
        if (squad.Order == SquadOrder.Attack) UpdateTarget(game, squad);
    }

    /// <summary>Removes a wounded or dead member from the squad. This shakes the others.</summary>
    public static void Lose(GameState game, Resident member)
    {
        if (game.FindSquad(member.SquadId) is not { } squad) return;
        float shock = LossShock / MembersOf(game, squad).Count();
        squad.Morale = Math.Max(0, squad.Morale - shock * (IsLeaderNear(game, squad) ? LeaderShockFactor : 1f));
        member.SquadId = 0;
        if (member is { Soldier: SoldierKind.None, IsLevy: false }) member.Weapon = Weapon.None;
    }

    public static void LeaderDied(GameState game)
    {
        foreach (Squad squad in game.Squads) squad.Morale = Math.Max(0, squad.Morale - LeaderDeathShock);
    }

    /// <returns>False if the member is eating or warming up and behaves like anyone else.</returns>
    public static bool Advance(GameState game, Resident member)
    {
        Squad squad = game.FindSquad(member.SquadId)!;
        bool isBusy = member.Activity is Activity.GoingToEat or Activity.Eating or Activity.GoingToFire or Activity.Warming
            || member.Task.Kind == TaskKind.Deliver;
        // While eating and warming up, only those in danger themselves fight.
        if (isBusy && (squad.Order == SquadOrder.Retreat || !IsEnemyNear(game, member, SelfDefenseRange))) return false;

        if (FindEnemy(game, squad, member) is { } enemy)
        {
            if (member.Activity != Activity.Fighting || member.TargetId != enemy.Id) Defense.StartFight(member, enemy, Activity.Fighting);
            if (WaitsForOthers(game, squad, member, enemy)) return true;
            if (Fighting.Pursue(game, member, enemy, Defense.GetAttack(game, member, enemy))) return true;
        }
        if (member.Activity == Activity.Fighting)
        {
            // Finish the last step after the fight.
            member.Activity = Activity.Marching;
            member.TargetId = 0;
            Movement.KeepOnlyCurrentStep(member);
        }
        // On a campaign everyone lives on provisions and warms up at their own fire.
        bool isOnCampaign = CampaignBehavior.IsAway(game, member);
        if (member.NextTile is not null)
        {
            if (!Movement.Advance(member)) return true;
            if ((isOnCampaign || !ResidentBehavior.CannotGoOn(game, member)) && member.NextTile is not null)
            {
                Movement.BeginStep(game.Map, member);
                return true;
            }
        }
        if (member.WaitTicks > 0 && member.Tile == member.Post)
        {
            member.WaitTicks--;
            return true;
        }
        ResidentBehavior.Stop(member);
        if (game.Pathfinder.IsBusy) return true;
        // In quiet times soldiers look after themselves like everyone else, otherwise only just before starving or freezing.
        bool isCalm = squad.IsStanding && squad.Order == SquadOrder.Hold && !IsEnemyNear(game, member, EnemyNearRange);
        if (!isOnCampaign && ResidentBehavior.TryMeetNeeds(game, member, isUrgent: squad.Order != SquadOrder.Retreat && !isCalm)) return true;
        if (!isOnCampaign && isCalm && member.Carrying is not null && Work.TryStart(game, member)) return true;
        GoToPost(game, member);
        return true;
    }

    /// <summary>On the road the escorts fight anyone who ambushes their caravan. Those who lost heart only defend themselves.</summary>
    /// <returns>True if the member fought this tick.</returns>
    public static bool TryFightAsEscort(GameState game, Resident member)
    {
        if (game.FindSquad(member.SquadId) is not { } squad) return false;
        Enemy? enemy = FindNearest(game, member.Tile, e => e is Bandit bandit && bandit.CaravanId == member.CaravanId
            && (squad.IsRouted ? bandit.TargetId == member.Id && Fighting.Distance(bandit.Tile, member.Tile) <= 1 : Fighting.Distance(bandit.Tile, member.Tile) <= EscortRange));
        if (enemy is null) return false;
        if (member.Activity != Activity.Fighting || member.TargetId != enemy.Id) Defense.StartFight(member, enemy, Activity.Fighting);
        return Fighting.Pursue(game, member, enemy, Defense.GetAttack(game, member, enemy));
    }

    /// <summary>Calls the squad to the trading post where the caravan gathers.</summary>
    public static void StartEscort(GameState game, Squad squad, int caravanId, TilePos place)
    {
        squad.CaravanId = caravanId;
        SetOrder(game, squad, SquadOrder.Hold, place);
    }

    /// <summary>The squad then stands ready again, at first in front of the trading post.</summary>
    public static void EndEscort(GameState game, Squad squad, TilePos place)
    {
        squad.CaravanId = 0;
        SetOrder(game, squad, SquadOrder.Hold, place);
    }

    /// <summary>Holds the squad at this place. Only for campaigns, because the player cannot reach them on the road.</summary>
    public static void Station(GameState game, Squad squad, TilePos place) => SetOrder(game, squad, SquadOrder.Hold, place);

    /// <summary>Whether the squad takes no orders right now. Outside a foreign village it listens again.</summary>
    public static bool IsOutOfReach(GameState game, Squad squad) =>
        squad.IsEscorting || game.FindCampaign(squad.CampaignId) is { State: not CampaignState.Camping };

    private static bool IsTooFar(GameState game, Squad squad, TilePos tile) =>
        game.FindCampaign(squad.CampaignId) is { } campaign && Fighting.Distance(campaign.CampSite, tile) > CampaignBehavior.OrderRange;

    public static IEnumerable<Resident> MembersOf(GameState game, Squad squad) => game.Residents.Where(r => r.SquadId == squad.Id);

    private static bool IsEnemyNear(GameState game, Resident member, int range) =>
        game.Enemies.Any(a => a.IsHunting && Fighting.Distance(a.Tile, member.Tile) <= range);

    private static Squad? FindOpenSquad(GameState game, bool isProfessional) => game.Squads.FirstOrDefault(s =>
        s.IsProfessional == isProfessional && !s.IsLevy && !s.IsRouted && !s.IsAway && MembersOf(game, s).Count() < Squad.MaxMembers);

    private static Squad CreateSquad(GameState game, TilePos position, bool isProfessional, int vassalId = 0)
    {
        int id = 1;
        while (game.FindSquad(id) is not null) id++;
        var squad = new Squad { Id = id, Position = position, IsProfessional = isProfessional, VassalId = vassalId };
        game.AddSquad(squad);
        return squad;
    }

    private static void SetOrder(GameState game, Squad squad, SquadOrder order, TilePos position, int targetId = 0)
    {
        squad.Order = order;
        squad.Position = position;
        squad.TargetId = targetId;
        AssignPosts(game, squad);
        foreach (Resident member in MembersOf(game, squad))
        {
            if (member.Activity is not (Activity.Marching or Activity.OnGuard)) continue;
            Movement.KeepOnlyCurrentStep(member);
            member.WaitTicks = 0;
        }
    }

    /// <summary>Everyone gets their own tile around the place, the nearest first.</summary>
    private static void AssignPosts(GameState game, Squad squad)
    {
        HashSet<TilePos> taken = game.Residents.Where(r => r.SquadId != 0 && r.SquadId != squad.Id).Select(r => r.Post).ToHashSet();
        var free = new Queue<TilePos>(FindPosts(game, squad.Position).Where(t => !taken.Contains(t) && !IsAtCampFire(game, t) && !IsTooNearVillage(game, squad, t)));
        foreach (Resident member in MembersOf(game, squad)) member.Post = free.TryDequeue(out TilePos post) ? post : squad.Position;
    }

    /// <summary>In the field camp nobody stands close enough to the village for the defenders to attack.</summary>
    private static bool IsTooNearVillage(GameState game, Squad squad, TilePos tile) =>
        game.FindCampaign(squad.CampaignId) is { } campaign && squad.Position == campaign.CampSite
        && game.FindNeighbor(campaign.NeighborId)!.DistanceTo(tile) <= Neighbors.Neighbor.Radius + BattleBehavior.ChaseBeyondVillage;

    /// <summary>One tile around the fire of a field camp stays free.</summary>
    private static bool IsAtCampFire(GameState game, TilePos tile) =>
        game.Campaigns.Any(c => c.State == CampaignState.Camping && Fighting.Distance(c.CampSite, tile) <= 1);

    private static IEnumerable<TilePos> FindPosts(GameState game, TilePos center)
    {
        // Connected tiles only, so that nobody ends up behind a house or on the far bank.
        var seen = new HashSet<TilePos> { center };
        var open = new Queue<TilePos>([center]);
        while (open.TryDequeue(out TilePos tile))
        {
            if (!game.Map.IsWalkable(tile)) continue;
            yield return tile;
            foreach (TilePos next in new TilePos[] { new(tile.X, tile.Y + 1), new(tile.X - 1, tile.Y), new(tile.X + 1, tile.Y), new(tile.X, tile.Y - 1) })
            {
                if (Fighting.Distance(next, center) <= MaxPostDistance && seen.Add(next)) open.Enqueue(next);
            }
        }
    }

    private static void GoToPost(GameState game, Resident member)
    {
        if (member.Tile != member.Post && Movement.TryStart(game, member, [member.Post]))
        {
            member.Activity = Activity.Marching;
            return;
        }
        // If the post has been built over in the meantime, the member stays put.
        member.Post = member.Tile;
        member.Activity = Activity.OnGuard;
        member.WaitTicks = GuardTicks;
    }

    private static Enemy? FindEnemy(GameState game, Squad squad, Resident member)
    {
        if (!game.HasEnemies) return null;
        if (squad.Order == SquadOrder.Retreat)
        {
            // While fleeing, only those who cannot get further fight back.
            return member.Tile == member.Post ? FindNearest(game, member.Tile, a => Fighting.Distance(a.Tile, member.Tile) <= 1) : null;
        }
        if (squad.Order == SquadOrder.Attack && game.FindEnemy(squad.TargetId) is { } target)
        {
            // Anyone attacked on the way defends themselves first.
            return FindNearest(game, member.Tile, a => a.TargetId == member.Id && Fighting.Distance(a.Tile, member.Tile) <= 1) ?? target;
        }
        return FindNearest(game, member.Tile, a =>
            Fighting.Distance(a.Tile, squad.Position) <= GuardRange || (squad.IsStanding && squad.CampaignId == 0 && IsAtStorage(game, a.Tile)) || Fighting.Distance(a.Tile, member.Tile) <= SelfDefenseRange);
    }

    /// <summary>Outside a bandit camp or village the squad gathers, otherwise they would run into all guards one by one.</summary>
    private static bool WaitsForOthers(GameState game, Squad squad, Resident member, Enemy enemy)
    {
        if (squad.Order != SquadOrder.Attack || member.NextTile is not null || enemy is not (Bandit { State: BanditState.Guarding, TargetId: 0 } or Defender { TargetId: 0 })) return false;
        int distance = Fighting.Distance(member.Tile, enemy.Tile);
        return distance is > BanditBehavior.Territory and <= GatherRange && MembersOf(game, squad).Any(m => m.Activity == Activity.Fighting
            && Fighting.Distance(m.Tile, enemy.Tile) > distance + MaxGap && Fighting.Distance(m.Tile, member.Tile) <= GatherRange);
    }

    /// <summary>Besides their post, professional soldiers also guard the supplies. The militia stands there too in an emergency.</summary>
    private static bool IsAtStorage(GameState game, TilePos tile) =>
        game.Map.Structures.Any(s => s.Kind == StructureKind.Storage && s.DistanceTo(tile) <= GuardRange);

    private static Enemy? FindNearest(GameState game, TilePos tile, Func<Enemy, bool> isEnemy) =>
        game.Enemies.Where(a => !a.IsLeaving && isEnemy(a)).MinBy(a => (Fighting.Distance(a.Tile, tile), a.Id));

    /// <summary>If the target is dead or gone, the next animal nearby follows. Otherwise the squad holds its position.</summary>
    private static void UpdateTarget(GameState game, Squad squad)
    {
        TilePos center = FindCenter(game, squad);
        Enemy? target = game.FindEnemy(squad.TargetId);
        bool isGone = target is null
            || (target.IsLeaving && MembersOf(game, squad).All(m => Fighting.Distance(m.Tile, target.Tile) > LetsGoRange));
        if (!isGone) return;

        // An attack on the camp continues even if the first guard falls before everyone has arrived.
        BanditCamp? camp = game.Camp is { } c && (c.DistanceTo(center) <= CampRange || c.DistanceTo(squad.Position) <= CampRange) ? c : null;
        Enemy? next = FindNearest(game, center, a => Fighting.Distance(a.Tile, center) <= NextTargetRange);
        if (next is null && camp is not null) next = BanditBehavior.FindGuard(game, camp, center);
        if (next is null && game.FindCampaign(squad.CampaignId) is { } campaign) next = BattleBehavior.FindDefender(game, campaign.NeighborId, center);
        if (next is not null) squad.TargetId = next.Id;
        // Once all guards are defeated, the squad moves into the camp.
        else if (camp is not null) SetOrder(game, squad, SquadOrder.Hold, camp.Door);
        else SetOrder(game, squad, SquadOrder.Hold, center);
    }

    /// <summary>Tile of the member closest to the middle of the squad.</summary>
    private static TilePos FindCenter(GameState game, Squad squad)
    {
        List<TilePos> tiles = MembersOf(game, squad).Select(m => m.NextTile ?? m.Tile).ToList();
        if (tiles.Count == 0) return squad.Position;
        var middle = new TilePos((int)tiles.Average(t => t.X), (int)tiles.Average(t => t.Y));
        return tiles.MinBy(t => (Fighting.Distance(t, middle), t.X, t.Y));
    }

    private static TilePos FindRefuge(GameState game)
    {
        Structure? fire = game.Map.Structures.FirstOrDefault(s => s.Kind == StructureKind.Campfire);
        return fire?.AccessTiles.LastOrDefault(game.Map.IsWalkable, game.Map.Start) ?? game.Map.Start;
    }

    /// <summary>Morale without combat: brave members, pay and a leader nearby raise it.</summary>
    private static float GetRestingMorale(GameState game, Squad squad)
    {
        List<Resident> members = MembersOf(game, squad).ToList();
        if (members.Count == 0) return 0;
        float brave = members.Count(m => m.Traits.Contains(Trait.Brave)) / (float)members.Count;
        float discipline = !squad.IsProfessional ? 0 : DisciplineBonus + (members.TrueForAll(m => m.IsPaid) ? PaidBonus : 0);
        float leadership = IsLeaderNear(game, squad) ? game.Leader!.Leadership : 0;
        return Math.Min(Squad.MaxMorale, BaseMorale + discipline + BraveBonus * brave + MoralePerLeadership * leadership);
    }

    public static bool IsLeaderNear(GameState game, Squad squad) =>
        game.Leader is { } leader && MembersOf(game, squad).Any(m => Fighting.Distance(m.Tile, leader.Tile) <= LeaderRange);
}
