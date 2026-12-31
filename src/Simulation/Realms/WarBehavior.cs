using Crownless.Simulation.Economy;
using Crownless.Simulation.Neighbors;
using Crownless.Simulation.Time;

namespace Crownless.Simulation.Realms;

/// <summary>Wars between foreign kingdoms: declaration, attacks on villages, weariness and peace. All numbers are starting values.</summary>
internal static class WarBehavior
{
    // Declaration
    private const int DeclarePercentPerDay = 4;

    /// <summary>Nobody starts a war against an opponent who is much stronger.</summary>
    private const double NeededStrength = 0.8;

    // Course
    private const double HomeAdvantage = 1.1;

    /// <summary>The capital supports its vassals, and they support the capital.</summary>
    private const double HelpShare = 0.4;

    /// <summary>An army only sets out if it is at least this strong compared with the defenders.</summary>
    private const double NeededAdvantage = 1;

    /// <summary>As long as there are vassals to win, the capital is only attacked with this superiority.</summary>
    private const double AdvantageAgainstCapital = 1.5;
    private const int RestDays = 4;

    // Weariness
    private const float WearinessPerDay = 1f;
    private const float WearinessOfDefeat = 25f;
    private const float WearinessOfVictory = -5f;
    private const float LoyaltyPerDay = -0.1f;
    private const float DefeatLoyalty = -8f;

    // Peace
    private const int TruceDays = GameDate.DaysPerYear;

    /// <summary>Whoever is this much more weary has lost the war.</summary>
    private const float ClearDefeat = 20f;
    private const double Reparations = 0.3;
    private const double LootShare = 0.2;

    public static void StartDay(GameState game)
    {
        foreach (War war in game.Wars.ToArray())
        {
            Kingdom attacker = game.FindKingdom(war.Attacker.KingdomId)!, defender = game.FindKingdom(war.Defender.KingdomId)!;
            foreach ((Kingdom kingdom, WarSide side) in new[] { (attacker, war.Attacker), (defender, war.Defender) })
            {
                side.Tire(WearinessPerDay);
                foreach (Neighbor vassal in game.VassalsOf(kingdom)) vassal.Fealty!.Bond.ChangeLoyalty(LoyaltyPerDay);
            }
            if (Math.Max(war.Attacker.Weariness, war.Defender.Weariness) >= WarSide.MaxWeariness)
            {
                MakePeace(game, war);
                continue;
            }
            if (game.Date.Season == Season.Winter) continue;
            // Searching for a route is expensive, so only one side plans per day.
            if (!TryMarch(game, attacker, defender, war.Attacker)) TryMarch(game, defender, attacker, war.Defender);
        }
        if (game.Date.Season != Season.Winter && game.Date.Tick >= game.TruceTick) TryDeclare(game);
    }

    /// <summary>How well a village is defended, including help from its kingdom.</summary>
    public static double GetDefense(GameState game, Neighbor village)
    {
        double help = village.Fealty is { } fealty ? RealmBehavior.GetStrength(game.FindNeighbor(fealty.LordId)!)
            : game.FindKingdom(village.Id) is { } kingdom ? game.VassalsOf(kingdom).Sum(RealmBehavior.GetStrength) : 0;
        return RealmBehavior.GetStrength(village) * HomeAdvantage + help * HelpShare + RevoltBehavior.GetGuardStrength(game, village);
    }

    /// <summary>The army has arrived. The battle is only calculated.</summary>
    public static void Assault(GameState game, Kingdom kingdom, March march, Neighbor target)
    {
        War war = game.WarOf(kingdom)!;
        Kingdom enemy = game.EnemyOf(kingdom)!;
        Neighbor capital = game.FindNeighbor(kingdom.CapitalId)!, enemyCapital = game.FindNeighbor(enemy.CapitalId)!;
        bool isWon = KingdomBehavior.IsWon(game, MarchBehavior.GetStrength(game, march), GetDefense(game, target));
        PleaBehavior.AfterBattle(game, target, kingdom);
        MarchBehavior.Suffer(game, march, isWon);
        KingdomBehavior.Suffer(target, isWon ? 2 : 1);
        war.SideOf(isWon ? kingdom : enemy)!.Tire(WearinessOfVictory);
        war.SideOf(isWon ? enemy : kingdom)!.Tire(WearinessOfDefeat);
        war.SideOf(kingdom)!.NextMarchTick = game.Date.Tick + RestDays * GameDate.TicksPerDay;
        foreach (Neighbor vassal in game.VassalsOf(isWon ? enemy : kingdom)) vassal.Fealty!.Bond.ChangeLoyalty(DefeatLoyalty);
        if (!isWon)
        {
            game.AddNews(new WarAttackRepelled(capital.Name, target.Name));
            return;
        }

        var loot = new Goods(Resource.Gold, (int)(target.Stock[Resource.Gold] * LootShare));
        if (loot.Amount > 0 && target.Stock.TryTake(loot)) capital.Stock.Add(loot);
        bool isCapital = target == enemyCapital, hasRoom = game.VassalsOf(kingdom).Count() < Kingdom.MaxVassals;
        if (isCapital) KingdomBehavior.Dissolve(game, enemy);
        else KingdomBehavior.Release(game, target);
        if (hasRoom)
        {
            if (target.Alliance is not null) AllianceBehavior.End(game, target, AllianceEnd.Conquered);
            KingdomBehavior.Bind(kingdom, target);
        }
        game.AddNews(isCapital ? new WarCapitalTaken(capital.Name, target.Name, hasRoom) : new WarVillageTaken(capital.Name, target.Name, enemyCapital.Name, hasRoom));
    }

    /// <returns>Whether the kingdom looked for a route today.</returns>
    private static bool TryMarch(GameState game, Kingdom kingdom, Kingdom enemy, WarSide side)
    {
        if (kingdom.March is not null || game.Date.Tick < side.NextMarchTick || game.Invasion?.KingdomId == kingdom.CapitalId) return false;
        Neighbor capital = game.FindNeighbor(kingdom.CapitalId)!;
        if (capital.IsHungry) return false;
        double strength = MarchBehavior.GetStrength(game, kingdom);
        bool hasVassals = game.VassalsOf(enemy).Any();
        Neighbor? target = game.VassalsOf(enemy).Append(game.FindNeighbor(enemy.CapitalId)!)
            .Where(v => !v.IsAbandoned && v.Battle is null && strength >= GetDefense(game, v) * (v.Id == enemy.CapitalId && hasVassals ? AdvantageAgainstCapital : NeededAdvantage))
            .MinBy(v => (NeighborTrade.Distance(v, capital), v.Id));
        if (target is null || !MarchBehavior.TryStart(game, kingdom, target, isWar: true)) side.NextMarchTick = game.Date.Tick + RestDays * GameDate.TicksPerDay;
        return target is not null;
    }

    private static void TryDeclare(GameState game)
    {
        // Whoever stands together against you does not quarrel.
        if (game.HasPact) return;
        List<Kingdom> ready = game.Kingdoms.Where(k => IsReady(game, k)).ToList();
        foreach (Kingdom kingdom in ready)
        {
            Neighbor capital = game.FindNeighbor(kingdom.CapitalId)!;
            Kingdom? enemy = ready.Where(k => k != kingdom && game.WarOf(k) is null).MinBy(k => (NeighborTrade.Distance(game.FindNeighbor(k.CapitalId)!, capital), k.CapitalId));
            if (enemy is null || game.WarOf(kingdom) is not null || capital.IsHungry) continue;
            if (KingdomBehavior.GetStrength(game, kingdom) < KingdomBehavior.GetStrength(game, enemy) * NeededStrength) continue;
            if (game.Random.Next(100) >= DeclarePercentPerDay) continue;
            Declare(game, kingdom, enemy);
        }
    }

    public static void Declare(GameState game, Kingdom kingdom, Kingdom enemy)
    {
        game.AddWar(new War { Attacker = new WarSide { KingdomId = kingdom.CapitalId }, Defender = new WarSide { KingdomId = enemy.CapitalId }, StartTick = game.Date.Tick });
        game.AddNews(new WarDeclared(NameOf(game, kingdom.CapitalId), NameOf(game, enemy.CapitalId)));
    }

    /// <summary>Anyone who currently deals with you waits with the next war.</summary>
    private static bool IsReady(GameState game, Kingdom kingdom) => game.WarOf(kingdom) is null && game.Date.Tick >= kingdom.NextWarTick && kingdom.March is null
        && !kingdom.IsAngry && game.Envoy?.KingdomId != kingdom.CapitalId && game.Invasion?.KingdomId != kingdom.CapitalId;

    private static void MakePeace(GameState game, War war)
    {
        (WarSide loser, WarSide winner) = war.Attacker.Weariness >= war.Defender.Weariness ? (war.Attacker, war.Defender) : (war.Defender, war.Attacker);
        bool isClear = loser.Weariness - winner.Weariness >= ClearDefeat;
        if (isClear)
        {
            Stock treasury = game.FindNeighbor(loser.KingdomId)!.Stock;
            var gold = new Goods(Resource.Gold, (int)(treasury[Resource.Gold] * Reparations));
            if (gold.Amount > 0 && treasury.TryTake(gold)) game.FindNeighbor(winner.KingdomId)!.Stock.Add(gold);
        }
        game.RemoveWar(war);
        foreach (WarSide side in new[] { war.Attacker, war.Defender })
        {
            Kingdom kingdom = game.FindKingdom(side.KingdomId)!;
            kingdom.NextWarTick = game.Date.Tick + TruceDays * GameDate.TicksPerDay;
            // An army that is still gathering does not set out any more. The others turn back on their own.
            if (kingdom.March is { IsWar: true, HasStarted: false }) kingdom.March = null;
        }
        game.AddNews(new WarEnded(NameOf(game, winner.KingdomId), NameOf(game, loser.KingdomId), isClear));
    }

    private static string NameOf(GameState game, int villageId) => game.FindNeighbor(villageId)!.Name;
}
