using Crownless.Simulation.Economy;
using Crownless.Simulation.Neighbors;
using Crownless.Simulation.People;
using Crownless.Simulation.Realms;
using Crownless.Simulation.World;

namespace Crownless.Simulation.Combat;

/// <summary>The battle for a foreign village: some of its people resist until the village surrenders or the attackers withdraw.</summary>
internal static class BattleBehavior
{
    // Defenders
    private static readonly Attack Sword = new(1, 9, 15, 15);
    private static readonly Attack Bow = new(4, 6, 12, 20);
    private static readonly Attack BareHands = new(1, 4, 8, 16);
    public const int Looks = 64;

    // Distances in tiles
    private const int Sight = 10;

    /// <summary>Beyond this distance from the village border they let fleeing enemies go.</summary>
    public const int ChaseBeyondVillage = 2;

    /// <summary>How far from the village fire they face the attackers.</summary>
    private const int FrontDistance = 5;
    private const int MaxPostDistance = 8;
    private const int PostTicks = 40;

    /// <summary>Below this a defender no longer fights.</summary>
    private const float OutBelow = 35f;
    private const int DiesPercent = 25;
    private const int StaysDownPercent = 45;

    /// <summary>Share of your own people who do not survive being wounded.</summary>
    private const int AttackerDiesPercent = 20;

    /// <summary>When only this share is left, the village surrenders.</summary>
    private const float GivesUpAt = 0.4f;

    /// <summary>If nobody attacks for this long, the assault has failed.</summary>
    private const int PatienceTicks = 100;

    // Consequences
    public const float AttackReputation = -6f;
    public const float PlunderReputation = -10f;
    public const float SubjugateReputation = -4f;
    private const float AttackedRelation = -40f;
    private const float PlunderedRelation = -30f;
    private const float AttackOutrage = -8f;
    private const float PlunderOutrage = -12f;
    private const float SubjugateOutrage = -5f;
    private const float PlunderedMood = -30f;

    /// <summary>Nobody takes more than this, so the village can live on.</summary>
    private const int LootDivisor = 2;

    /// <summary>All squads of this campaign attack. On the first order the village takes up arms.</summary>
    public static OrderResult Attack(GameState game, Campaign campaign)
    {
        if (campaign.State != CampaignState.Camping) return OrderResult.Travelling;
        List<Squad> squads = game.Squads.Where(s => s.CampaignId == campaign.Id && !s.IsRouted).ToList();
        if (squads.Count == 0) return OrderResult.Routed;
        Neighbor village = game.FindNeighbor(campaign.NeighborId)!;
        if (village.Vassalage is not null && village.Battle is not { IsRevolt: true }) return OrderResult.OwnVassal;
        if (village.Alliance is not null) return OrderResult.Ally;
        if (village.IsAbandoned || village.Battle is { IsWon: true }) return OrderResult.Unreachable;

        if (village.Battle is null) Begin(game, campaign, village);
        village.Battle!.QuietTicks = 0;
        foreach (Squad squad in squads)
        {
            if (FindDefender(game, village.Id, campaign.CampSite) is { } defender) SquadBehavior.Attack(game, squad, defender);
        }
        return OrderResult.Ok;
    }

    /// <summary>A vassal rises up. All squads on site join the fight immediately.</summary>
    public static void StartRevolt(GameState game, Campaign garrison, Neighbor village)
    {
        Begin(game, garrison, village, isRevolt: true);
        foreach (Campaign campaign in AttackersOf(game, village).ToList()) Attack(game, campaign);
    }

    /// <summary>The nearest defender who is still fighting.</summary>
    public static Defender? FindDefender(GameState game, int neighborId, TilePos from) => Standing(game, neighborId).MinBy(d => (Fighting.Distance(d.Tile, from), d.Id));

    /// <summary>Whether there is fighting at the target of this campaign right now.</summary>
    public static bool IsFighting(GameState game, Campaign campaign) => game.FindNeighbor(campaign.NeighborId)?.Battle is { IsWon: false };

    /// <summary>Anyone wounded in the contested village stays down until the battle is decided.</summary>
    public static bool IsDown(GameState game, Campaign campaign, Resident member) =>
        member is { IsWounded: true, SquadId: 0 } && campaign.State == CampaignState.Camping
        && game.FindNeighbor(campaign.NeighborId) is { Battle.IsWon: false } village && village.Contains(member.Tile);

    /// <summary>Once per tick: checks whether a village surrenders or the assault has failed.</summary>
    public static void Update(GameState game)
    {
        foreach (Neighbor village in game.Neighbors)
        {
            if (village.Battle is not { } battle) continue;
            List<Campaign> campaigns = AttackersOf(game, village).ToList();
            if (battle.IsRevolt && !village.IsAbandoned && campaigns.Count == 0) Repel(game, village);
            else if (village.IsAbandoned || campaigns.Count == 0) End(game, village);
            else if (battle.IsWon)
            {
                if (!campaigns.Exists(c => c.Id == battle.CampaignId)) End(game, village);
            }
            else if (Standing(game, village.Id).Count() <= battle.Defenders * GivesUpAt) Win(game, village, battle);
            else if (campaigns.Exists(c => IsAttacking(game, village, c))) battle.QuietTicks = 0;
            else if (++battle.QuietTicks > PatienceTicks) Repel(game, village);
        }
    }

    public static void Advance(GameState game, Defender defender)
    {
        if (defender.IsInvader)
        {
            InvasionBehavior.Advance(game, defender);
            return;
        }
        if (defender.State == DefenderState.Standing && FindTarget(game, defender) is { } target)
        {
            defender.TargetId = target.Id;
            if (Fighting.Pursue(game, defender, target, GetAttack(defender))) return;
        }
        defender.TargetId = 0;
        if (defender.NextTile is not null)
        {
            if (Movement.Advance(defender) && defender.NextTile is not null) Movement.BeginStep(game.Map, defender);
        }
        else if (defender.State == DefenderState.Fleeing) GoInside(game, defender);
        else if (defender.WaitTicks > 0) defender.WaitTicks--;
        else if (defender.State == DefenderState.Standing)
        {
            if (defender.Tile != defender.Post) Movement.TryStart(game, defender, [defender.Post]);
            if (defender.NextTile is null) defender.WaitTicks = PostTicks;
        }
    }

    public static void TakeHit(GameState game, Creature attacker, Defender defender)
    {
        if (defender.State != DefenderState.Standing) return;
        if (defender.TargetId == 0) defender.TargetId = attacker.Id;
        if (defender.Health >= OutBelow) return;

        int fate = game.Random.Next(100);
        if (defender.Health > 0 && fate >= DiesPercent + StaysDownPercent)
        {
            RunHome(game, defender);
            return;
        }
        Neighbor village = game.FindNeighbor(defender.NeighborId)!;
        DropWeapon(game, village, defender);
        if (defender.Health <= 0 || fate < DiesPercent)
        {
            game.RemoveDefender(defender);
            village.Residents = Math.Max(0, village.Residents - 1);
            return;
        }
        defender.State = DefenderState.Down;
        defender.TargetId = 0;
        Movement.KeepOnlyCurrentStep(defender);
    }

    /// <summary>An attacker is wounded. Some do not survive it.</summary>
    /// <returns>True if the attacker died.</returns>
    public static bool IsFatal(GameState game) => game.Random.Next(100) < AttackerDiesPercent;

    /// <summary>What the campaign would take when plundering. Every healthy member carries as much as a bandit.</summary>
    public static IReadOnlyList<Goods> GetLoot(GameState game, Campaign campaign)
    {
        var left = new Stock();
        var loot = new Stock();
        foreach (Goods goods in game.FindNeighbor(campaign.NeighborId)!.Stock.Contents) left.Add(goods with { Amount = goods.Amount / LootDivisor });
        for (int i = CountAble(game, campaign); i > 0 && BanditBehavior.PickLoot(left) is { } load; i--)
        {
            left.TryTake(load);
            loot.Add(load);
        }
        return loot.Contents;
    }

    /// <summary>Wounded defenders the campaign could take along. Each of them needs a guard.</summary>
    public static int CountPossibleCaptives(GameState game, Campaign campaign) =>
        Math.Min(DefendersOf(game, campaign.NeighborId).Count(d => d.State == DefenderState.Down), CountAble(game, campaign));

    /// <summary>Decides the fate of the village after a victory. The campaign then returns home.</summary>
    public static bool TrySettle(GameState game, Campaign campaign, Settlement settlement, bool takesCaptives)
    {
        Neighbor village = game.FindNeighbor(campaign.NeighborId)!;
        if (village.Battle is not { IsWon: true } battle || battle.CampaignId != campaign.Id || campaign.State != CampaignState.Camping) return false;

        int captives = takesCaptives && settlement != Settlement.Subjugate ? CountPossibleCaptives(game, campaign) : 0;
        foreach (Defender defender in DefendersOf(game, village.Id).Where(d => d.State == DefenderState.Down).Take(captives).ToList())
        {
            game.RemoveDefender(defender);
            village.Residents = Math.Max(0, village.Residents - 1);
            CaptiveBehavior.Take(game, campaign, village, defender);
        }
        if (captives > 0) game.AddNews(new CaptivesTaken(village.Name, captives));

        if (settlement == Settlement.Subjugate)
        {
            Outrage(game, village, SubjugateReputation, SubjugateOutrage);
            RealmBehavior.Subjugate(game, village);
        }
        else if (settlement == Settlement.Plunder)
        {
            IReadOnlyList<Goods> loot = GetLoot(game, campaign);
            foreach (Goods goods in loot)
            {
                village.Stock.TryTake(goods);
                campaign.Cargo.Add(goods);
            }
            village.Mood = Math.Max(0, village.Mood + PlunderedMood);
            village.ChangeRelation(PlunderedRelation);
            Outrage(game, village, PlunderReputation, PlunderOutrage);
            game.AddNews(new VillagePlundered(village.Name, loot));
        }
        else game.AddNews(new VillageSpared(village.Name));
        End(game, village);
        CampaignBehavior.TryEnd(game, campaign);
        return true;
    }

    /// <summary>The campaign withdraws. Members still lying wounded in the contested village are left behind.</summary>
    public static void Leave(GameState game, Campaign campaign)
    {
        Neighbor village = game.FindNeighbor(campaign.NeighborId)!;
        if (village.Battle is not { } battle) return;
        if (battle.IsWon)
        {
            if (battle.CampaignId == campaign.Id) End(game, village);
        }
        else if (AttackersOf(game, village).All(c => c == campaign)) Repel(game, village);
        else Capture(game, village, campaign);
    }

    private static void Begin(GameState game, Campaign campaign, Neighbor village, bool isRevolt = false)
    {
        int count = village.Fighters;
        village.Battle = new Battle { CampaignId = campaign.Id, Defenders = count, IsRevolt = isRevolt };
        if (!isRevolt)
        {
            village.ChangeRelation(AttackedRelation);
            KingdomBehavior.Provoke(game, village);
            Outrage(game, village, AttackReputation, AttackOutrage);
        }

        List<TilePos> doors = Doors(game, village), posts = FindPosts(game, village, campaign.CampSite);
        int swords = Math.Min(count, village.Stock[Resource.Swords]), bows = Math.Min(count - swords, village.Stock[Resource.Bows]);
        for (int i = 0; i < count; i++)
        {
            // Swords stand in front, bows behind.
            Weapon weapon = i < swords ? Weapon.Sword : i >= count - bows ? Weapon.Bow : Weapon.None;
            game.AddDefender(new Defender
            {
                Id = game.NextAnimalId++,
                NeighborId = village.Id,
                Tile = doors[game.Random.Next(doors.Count)],
                Post = posts[Math.Min(i, posts.Count - 1)],
                Weapon = weapon,
                Look = game.Random.Next(Looks),
                IsFemale = game.Random.Next(2) == 0,
            });
        }
        game.AddNews(isRevolt ? new RevoltStarted(village.Name, count) : new VillageAttacked(village.Name, count));
    }

    private static void Win(GameState game, Neighbor village, Battle battle)
    {
        battle.IsWon = true;
        foreach (Defender defender in Standing(game, village.Id).ToList()) RunHome(game, defender);
        foreach (Squad squad in game.Squads.Where(s => s.Order == SquadOrder.Attack && AttackersOf(game, village).Any(c => c.Id == s.CampaignId))) SquadBehavior.Hold(game, squad);
        if (!battle.IsRevolt) game.AddNews(new VillageDefeated(village.Name));
        CaptiveBehavior.FreeOurs(game, village, AttackersOf(game, village).OrderBy(c => c.Id != battle.CampaignId).First());
        if (battle.IsRevolt)
        {
            RevoltBehavior.Crush(game, village);
            End(game, village);
            foreach (Campaign campaign in AttackersOf(game, village).ToList())
            {
                foreach (Squad squad in game.Squads.Where(s => s.CampaignId == campaign.Id && !s.IsRouted)) SquadBehavior.Station(game, squad, campaign.CampSite);
            }
            return;
        }
        // If the attacker who started the battle is gone, another one decides.
        if (game.FindCampaign(battle.CampaignId) is not { State: CampaignState.Camping } first || first.NeighborId != village.Id)
        {
            village.Battle = new Battle { CampaignId = AttackersOf(game, village).First().Id, Defenders = battle.Defenders, IsWon = true };
        }
    }

    private static void Repel(GameState game, Neighbor village)
    {
        int captured = AttackersOf(game, village).ToList().Sum(c => Capture(game, village, c));
        bool wasRevolt = village.Battle is { IsRevolt: true };
        End(game, village);
        if (wasRevolt) RevoltBehavior.Free(game, village, captured);
        else game.AddNews(new VillageHeldOut(village.Name, captured));
    }

    private static int Capture(GameState game, Neighbor village, Campaign campaign)
    {
        List<Resident> left = CampaignBehavior.MembersOf(game, campaign).Where(m => IsDown(game, campaign, m)).ToList();
        foreach (Resident member in left) CaptiveBehavior.Lose(game, village, member);
        return left.Count;
    }

    /// <summary>Everyone goes home. The wounded do not fight for the time being.</summary>
    private static void End(GameState game, Neighbor village)
    {
        village.Battle = null;
        foreach (Defender defender in DefendersOf(game, village.Id).ToList())
        {
            if (defender.State == DefenderState.Down) GoInside(game, defender);
            else if (defender.State == DefenderState.Standing) RunHome(game, defender);
        }
    }

    private static void RunHome(GameState game, Defender defender)
    {
        if (defender.IsInvader)
        {
            InvasionBehavior.RunHome(defender);
            return;
        }
        defender.State = DefenderState.Fleeing;
        defender.TargetId = 0;
        defender.WaitTicks = 0;
        if (!Movement.TryRedirect(game, defender, Doors(game, game.FindNeighbor(defender.NeighborId)!))) GoInside(game, defender);
    }

    private static void GoInside(GameState game, Defender defender)
    {
        game.RemoveDefender(defender);
        if (defender.Health < Fighting.WoundedBelow) game.FindNeighbor(defender.NeighborId)!.WoundedFighters++;
    }

    public static Resource? WeaponOf(Defender defender) => defender.Weapon switch { Weapon.Sword => Resource.Swords, Weapon.Bow => Resource.Bows, _ => null };

    /// <summary>The attackers take the weapon. In front of your village it is left for you.</summary>
    private static void DropWeapon(GameState game, Neighbor village, Defender defender)
    {
        Resource? weapon = WeaponOf(defender);
        defender.Weapon = Weapon.None;
        if (defender.IsInvader)
        {
            if (weapon is { } dropped) game.Stock[dropped]++;
            return;
        }
        if (weapon is { } resource && AttackersOf(game, village).FirstOrDefault() is { } campaign && village.Stock.TryTake(new Goods(resource, 1))) campaign.Cargo.Add(new Goods(resource, 1));
    }

    private static void Outrage(GameState game, Neighbor victim, float reputation, float relation)
    {
        game.ChangeReputation(reputation);
        foreach (Neighbor other in game.Neighbors.Where(n => n != victim)) other.ChangeRelation(relation);
    }

    private static IEnumerable<Campaign> AttackersOf(GameState game, Neighbor village) =>
        game.Campaigns.Where(c => c.NeighborId == village.Id && c.State == CampaignState.Camping);

    private static IEnumerable<Defender> Standing(GameState game, int neighborId) =>
        DefendersOf(game, neighborId).Where(d => d.State == DefenderState.Standing);

    /// <summary>Everyone currently defending their own village.</summary>
    private static IEnumerable<Defender> DefendersOf(GameState game, int neighborId) => game.Defenders.Where(d => !d.IsInvader && d.NeighborId == neighborId);

    private static int CountAble(GameState game, Campaign campaign) => CampaignBehavior.MembersOf(game, campaign).Count(m => m.SquadId != 0);

    private static bool IsAttacking(GameState game, Neighbor village, Campaign campaign) =>
        game.Squads.Any(s => s.CampaignId == campaign.Id && !s.IsRouted && s.Order != SquadOrder.Retreat
            && (s.Order == SquadOrder.Attack || SquadBehavior.MembersOf(game, s).Any(m => village.Contains(m.Tile))));

    public static Attack GetAttack(Defender defender) => defender.Weapon switch
    {
        Weapon.Sword => Sword,
        Weapon.Bow => Bow,
        _ => BareHands,
    };

    /// <summary>Defenders only attack fighters. Anyone lying on the ground is spared.</summary>
    private static Resident? FindTarget(GameState game, Defender defender)
    {
        Neighbor village = game.FindNeighbor(defender.NeighborId)!;
        Resident? best = null;
        int bestDistance = Sight + 1;
        foreach (Resident resident in game.Residents)
        {
            int distance = Fighting.Distance(resident.Tile, defender.Tile);
            if (distance >= bestDistance || resident.Health <= 0 || resident.IsWounded || resident.IsTravelling) continue;
            bool isAttacker = resident.SquadId != 0 ? game.FindCampaign(resident.CampaignId)?.NeighborId == village.Id
                : resident.Activity is Activity.Fighting or Activity.FollowingAttackOrder;
            if (!isAttacker || village.DistanceTo(resident.Tile) > Neighbor.Radius + ChaseBeyondVillage) continue;
            best = resident;
            bestDistance = distance;
        }
        return best;
    }

    /// <summary>Tiles in front of the inhabited houses, or by the village fire if need be.</summary>
    private static List<TilePos> Doors(GameState game, Neighbor village)
    {
        List<TilePos> doors = village.Houses.Take(village.InhabitedHouses)
            .Select(h => new TilePos(h.X, h.Y + Structure.Size)).Where(t => IsOpen(game, t)).ToList();
        return doors.Count > 0 ? doors : village.Square.Where(t => IsOpen(game, t)).DefaultIfEmpty(village.Center).ToList();
    }

    /// <summary>Tiles between the village fire and the attackers, the foremost first.</summary>
    private static List<TilePos> FindPosts(GameState game, Neighbor village, TilePos camp)
    {
        double dx = camp.X - village.Center.X, dy = camp.Y - village.Center.Y, length = Math.Max(1, Math.Max(Math.Abs(dx), Math.Abs(dy)));
        var front = new TilePos(village.Center.X + (int)(dx / length * FrontDistance), village.Center.Y + (int)(dy / length * FrontDistance));
        List<TilePos> posts =
        [
            .. from y in Enumerable.Range(village.Center.Y - MaxPostDistance, 2 * MaxPostDistance + 1)
               from x in Enumerable.Range(village.Center.X - MaxPostDistance, 2 * MaxPostDistance + 1)
               let tile = new TilePos(x, y)
               where IsOpen(game, tile)
               orderby Fighting.Distance(tile, front), Fighting.Distance(tile, camp), y, x
               select tile,
        ];
        return posts.Count > 0 ? posts : Doors(game, village);
    }

    private static bool IsOpen(GameState game, TilePos tile) => game.Map.Contains(tile) && game.Map.IsWalkable(tile) && game.IsOnMainland(tile);
}
