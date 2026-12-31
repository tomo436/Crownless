using Crownless.Simulation.Combat;
using Crownless.Simulation.Economy;
using Crownless.Simulation.Neighbors;
using Crownless.Simulation.Time;
using Crownless.Simulation.Trade;

namespace Crownless.Simulation.Realms;

/// <summary>Foreign kingdoms: strong villages subjugate weaker ones and eventually turn against you too. All numbers are starting values.</summary>
internal static class KingdomBehavior
{
    /// <summary>For this long at the start no village attacks another one.</summary>
    public const long TruceTicks = 2 * GameDate.TicksPerYear;

    // Conquests
    private const int FoundPercentPerDay = 5;

    /// <summary>While there is no kingdom, a founding becomes one percent more likely every few days.</summary>
    private const int DaysPerExtraPercent = 3;
    private const int ExpandPercentPerDay = 3;
    private const int DaysBetweenConquests = 25;

    /// <summary>At least this much time passes between two foundings.</summary>
    private const int DaysBetweenFoundings = 30;

    /// <summary>A village attacks only with this superiority.</summary>
    private const double NeededAdvantage = 1.25;
    private const double HomeAdvantage = 1.1;
    private const double Luck = 0.25;
    private const double VassalShare = 0.5;

    /// <summary>At least this many villages belong to nobody.</summary>
    private const int MinFreeVillages = 1;

    // Arms of the capital
    private const double ArmedShare = 0.7;
    private const int PricePerSword = 15;

    // Revolts against foreign lords
    private const int RevoltPercentPerDay = 10;

    /// <summary>The rest guards the capital.</summary>
    private const double RevoltShare = 0.55;
    private const double LordHelp = 0.25;
    private const float ProtectedLoyalty = 3f;
    private const float UnprotectedLoyalty = -5f;
    private const float FreedLoyaltyOfOthers = -5f;
    private const float DefeatLoyalty = -15f;

    // Against you
    private const int ThreatPercentPerDay = 5;
    private const int AngryThreatPercentPerDay = 30;
    private const int QuietDaysAfterFounding = 10;
    private const int MarchPercent = 40;
    private const int PeaceDaysAfterMarch = 20;

    /// <summary>While one kingdom is coming to you, the others wait for this long.</summary>
    private const int DaysBetweenThreats = 15;

    /// <summary>A young kingdom first gathers strength before it starts a war.</summary>
    private const int QuietDaysBeforeWar = 20;

    /// <summary>Smaller villages are not worth the journey.</summary>
    private const int MinVillagers = 10;

    public static void StartDay(GameState game)
    {
        foreach (Kingdom kingdom in game.Kingdoms.ToArray()) Rule(game, kingdom);
        WarBehavior.StartDay(game);
        if (game.Date.Season == Season.Winter || game.Date.Tick < game.TruceTick) return;

        foreach (Kingdom kingdom in game.Kingdoms.ToArray())
        {
            if (game.WarOf(kingdom) is null && game.Date.Tick >= kingdom.NextConquestTick && game.VassalsOf(kingdom).Count() < Kingdom.MaxVassals && game.Random.Next(100) < ExpandPercentPerDay) Expand(game, kingdom);
            Threaten(game, kingdom);
        }
        if (game.Kingdoms.Count < Kingdom.MaxCount && game.Date.Tick >= game.NextFoundingTick && game.Random.Next(100) < GetFoundPercent(game)) TryFound(game);
    }

    private static int GetFoundPercent(GameState game)
    {
        long days = (game.Date.Tick - Math.Max(game.TruceTick, game.NextFoundingTick)) / GameDate.TicksPerDay;
        return FoundPercentPerDay + (game.Kingdoms.Count == 0 ? (int)Math.Min(days / DaysPerExtraPercent, 100) : 0);
    }

    /// <summary>Fighting strength of the whole kingdom. Vassals send only some of their people.</summary>
    public static double GetStrength(GameState game, Kingdom kingdom) =>
        RealmBehavior.GetStrength(game.FindNeighbor(kingdom.CapitalId)!) + game.VassalsOf(kingdom).Sum(RealmBehavior.GetStrength) * VassalShare;

    /// <summary>Whether it belongs to a foreign kingdom it is still loyal to. It then does not negotiate with you.</summary>
    public static bool IsLoyal(GameState game, Neighbor village) =>
        village.Fealty is { Bond.Unrest: Unrest.None } || game.FindKingdom(village.Id) is not null
        // You cannot poach a village from your own lord.
        || (village.Fealty is { } fealty && fealty.LordId == game.Lord?.KingdomId);

    /// <summary>Support from the lord when bandits raid one of the vassals.</summary>
    public static double GetHelp(GameState game, Neighbor village) =>
        village.Fealty is { } fealty ? RealmBehavior.GetStrength(game.FindNeighbor(fealty.LordId)!) * LordHelp : 0;

    public static void AfterRaid(Neighbor village, bool isRepelled) => village.Fealty?.Bond.ChangeLoyalty(isRepelled ? ProtectedLoyalty : UnprotectedLoyalty);

    /// <summary>You attack a village of a kingdom or take it away.</summary>
    public static void Provoke(GameState game, Neighbor village)
    {
        if (game.KingdomOf(village) is not { } kingdom) return;
        LordBehavior.Rebel(game, kingdom);
        AllianceBehavior.TryBreak(game, game.FindNeighbor(kingdom.CapitalId)!);
        Anger(game, kingdom);
        // Whoever attacks one of them has both against them.
        if (AllianceBehavior.PartnerOf(game, kingdom) is { } partner) Anger(game, partner);
    }

    private static void Anger(GameState game, Kingdom kingdom)
    {
        kingdom.IsAngry = true;
        kingdom.PeaceUntilTick = Math.Min(kingdom.PeaceUntilTick, game.Date.Tick);
    }

    /// <summary>The village is yours now. If it was a capital, its kingdom falls apart.</summary>
    public static void Lose(GameState game, Neighbor village)
    {
        Provoke(game, village);
        Kingdom? kingdom = game.KingdomOf(village);
        Release(game, village);
        if (kingdom is not null && (kingdom.CapitalId == village.Id || HasNoVassals(game, kingdom))) Dissolve(game, kingdom);
    }

    /// <summary>The village no longer has a lord. Its people leave the armies of the kingdom.</summary>
    public static void Release(GameState game, Neighbor village)
    {
        InvasionBehavior.Recall(game, village);
        MarchBehavior.Recall(game, village);
        village.Fealty = null;
    }

    /// <summary>After a defeat outside your village the vassals waver too.</summary>
    public static void Humiliate(GameState game, Kingdom kingdom)
    {
        foreach (Neighbor vassal in game.VassalsOf(kingdom)) vassal.Fealty!.Bond.ChangeLoyalty(DefeatLoyalty);
    }

    /// <summary>It then leaves you alone for a while.</summary>
    public static void MakePeace(GameState game, Kingdom kingdom, int days)
    {
        kingdom.PeaceUntilTick = game.Date.Tick + days * GameDate.TicksPerDay;
        kingdom.IsAngry = false;
        foreach (Kingdom other in game.Kingdoms.Where(k => k != kingdom && !k.IsAngry)) other.PeaceUntilTick = Math.Max(other.PeaceUntilTick, game.Date.Tick + DaysBetweenThreats * GameDate.TicksPerDay);
    }

    /// <summary>Your village counts too while it is a vassal or the kingdom is still fighting for it. In a war it hopes to win its villages back.</summary>
    private static bool HasNoVassals(GameState game, Kingdom kingdom) => game.WarOf(kingdom) is null && !game.VassalsOf(kingdom).Any() && game.Lord?.KingdomId != kingdom.CapitalId
        && !(game.Invasion is { IsPunishment: true } army && army.KingdomId == kingdom.CapitalId);

    private static void Rule(GameState game, Kingdom kingdom)
    {
        Neighbor capital = game.FindNeighbor(kingdom.CapitalId)!;
        if (capital.IsAbandoned)
        {
            Dissolve(game, kingdom);
            return;
        }
        RulerBehavior.StartDay(game, kingdom);
        foreach (Neighbor vassal in game.VassalsOf(kingdom).ToList())
        {
            if (vassal.IsAbandoned)
            {
                Release(game, vassal);
                continue;
            }
            Vassalage bond = vassal.Fealty!.Bond;
            bond.ChangeLoyalty(RealmBehavior.GetLoyaltyPerYear(vassal, bond) / GameDate.DaysPerYear);
            if (bond.Unrest == Unrest.Rebellious && vassal.Battle is null && game.Date.Season != Season.Winter && game.Random.Next(100) < RevoltPercentPerDay) Revolt(game, kingdom, capital, vassal);
        }
        if (HasNoVassals(game, kingdom))
        {
            Dissolve(game, kingdom);
            return;
        }
        if (game.Date.Tick % GameDate.TicksPerSeason == 0 && game.Date.Season != Season.Winter) Collect(game, kingdom, capital);
    }

    private static void Collect(GameState game, Kingdom kingdom, Neighbor capital)
    {
        foreach (Neighbor vassal in game.VassalsOf(kingdom).Where(v => v.Fealty!.Bond.Unrest == Unrest.None && v.Battle is null))
        {
            foreach (Goods goods in RealmBehavior.GetTribute(vassal, vassal.Fealty!.Bond))
            {
                vassal.Stock.TryTake(goods);
                capital.Stock.Add(goods);
            }
        }
        BuyArms(capital);
    }

    /// <summary>The vassals' gold becomes weapons until enough fighters of the capital carry one.</summary>
    private static void BuyArms(Neighbor capital)
    {
        int missing = (int)(capital.Fighters * ArmedShare) - capital.Stock[Resource.Swords] - capital.Stock[Resource.Bows];
        int bought = Math.Min(missing, capital.Stock[Resource.Gold] / PricePerSword);
        if (bought <= 0) return;
        capital.Stock[Resource.Gold] -= bought * PricePerSword;
        capital.Stock[Resource.Swords] += bought;
    }

    /// <summary>The lord marches there with his own people. If he loses, the village is free.</summary>
    private static void Revolt(GameState game, Kingdom kingdom, Neighbor capital, Neighbor vassal)
    {
        if (Fight(game, RealmBehavior.GetStrength(capital) * RevoltShare, RealmBehavior.GetStrength(vassal) * HomeAdvantage, capital, vassal))
        {
            vassal.Fealty!.Bond.Loyalty = RealmBehavior.LoyaltyAfterVictory;
            game.AddNews(new KingdomCrushedRevolt(capital.Name, vassal.Name));
            return;
        }
        Release(game, vassal);
        foreach (Neighbor other in game.VassalsOf(kingdom)) other.Fealty!.Bond.ChangeLoyalty(FreedLoyaltyOfOthers);
        game.AddNews(new KingdomLostVillage(capital.Name, vassal.Name));
    }

    public static void Dissolve(GameState game, Kingdom kingdom)
    {
        MarchBehavior.End(game, kingdom);
        game.HasPact = false;
        if (game.WarOf(kingdom) is { } war)
        {
            // The opponent has to recover too.
            game.EnemyOf(kingdom)!.NextWarTick = game.Date.Tick + QuietDaysBeforeWar * GameDate.TicksPerDay;
            game.RemoveWar(war);
        }
        foreach (Neighbor vassal in game.VassalsOf(kingdom).ToList()) vassal.Fealty = null;
        game.RemoveKingdom(kingdom);
        game.NextFoundingTick = game.Date.Tick + DaysBetweenConquests * GameDate.TicksPerDay;
        game.AddNews(new KingdomFell(game.FindNeighbor(kingdom.CapitalId)!.Name));
        LordBehavior.OnFall(game, kingdom);
    }

    /// <summary>The strongest free village tries first.</summary>
    private static void TryFound(GameState game)
    {
        List<Neighbor> free = FreeVillages(game).ToList();
        // Attacker and target are no longer free afterwards.
        if (free.Count < MinFreeVillages + 2) return;
        // You are not caught between two allied kingdoms.
        bool hasKingdom = AllianceBehavior.HasKingdom(game);
        if (free.Where(v => !v.IsHungry && v.Battle is null && !(hasKingdom && v.Alliance is not null)).OrderByDescending(RealmBehavior.GetStrength).ThenBy(v => v.Id).FirstOrDefault() is not { } capital) return;
        double strength = RealmBehavior.GetStrength(capital);
        if (PickTarget(game, capital, strength, sparesAllies: true) is not { } target) return;
        if (!Fight(game, strength, RealmBehavior.GetStrength(target) * HomeAdvantage, capital, target))
        {
            game.NextFoundingTick = game.Date.Tick + DaysBetweenConquests * GameDate.TicksPerDay;
            game.AddNews(new VillageResisted(capital.Name, target.Name));
            return;
        }
        int color = Enumerable.Range(0, Kingdom.MaxCount).First(c => game.Kingdoms.All(k => k.Color != c));
        var kingdom = new Kingdom
        {
            CapitalId = capital.Id,
            Color = color,
            Tribute = RulerBehavior.PickTribute(game),
            NextConquestTick = game.Date.Tick + DaysBetweenConquests * GameDate.TicksPerDay,
            PeaceUntilTick = game.Date.Tick + QuietDaysAfterFounding * GameDate.TicksPerDay,
            NextWarTick = game.Date.Tick + QuietDaysBeforeWar * GameDate.TicksPerDay,
        };
        game.AddKingdom(kingdom);
        Bind(kingdom, target);
        game.NextFoundingTick = game.Date.Tick + DaysBetweenFoundings * GameDate.TicksPerDay;
        game.AddNews(new KingdomFounded(capital.Name, target.Name));
    }

    private static void Expand(GameState game, Kingdom kingdom)
    {
        if (FreeVillages(game).Count() <= MinFreeVillages) return;
        Neighbor capital = game.FindNeighbor(kingdom.CapitalId)!;
        double strength = GetStrength(game, kingdom);
        // Attacking one of your allies takes an army that is really on the road, so that you can help.
        if (capital.IsHungry || PickTarget(game, capital, strength, sparesAllies: capital.Alliance is not null || kingdom.March is not null) is not { } target) return;
        kingdom.NextConquestTick = game.Date.Tick + DaysBetweenConquests * GameDate.TicksPerDay;
        if (target.Alliance is not null)
        {
            if (MarchBehavior.TryStart(game, kingdom, target, isWar: false)) game.AddNews(new AllyThreatened(capital.Name, target.Name, MarchBehavior.GetDaysLeft(game, kingdom.March!)));
            return;
        }
        if (Fight(game, strength, RealmBehavior.GetStrength(target) * HomeAdvantage, capital, target))
        {
            Bind(kingdom, target);
            game.AddNews(new KingdomTookVillage(capital.Name, target.Name));
        }
        else game.AddNews(new VillageResisted(capital.Name, target.Name));
    }

    /// <summary>Either an envoy comes to you or an army marches against one of your vassals.</summary>
    private static void Threaten(GameState game, Kingdom kingdom)
    {
        // As a vassal you are under the protection of your lord.
        if (game.Lord is not null || AllianceBehavior.IsAllied(game, kingdom) || game.Date.Tick < kingdom.PeaceUntilTick || kingdom.March is not null || game.Envoy is not null || game.Invasion is not null) return;
        // Two wars at once are too much, unless you force one on it.
        if (game.WarOf(kingdom) is not null && !kingdom.IsAngry) return;
        if (game.Random.Next(100) >= (kingdom.IsAngry ? AngryThreatPercentPerDay : ThreatPercentPerDay)) return;
        if (game.Random.Next(100) < MarchPercent && TryMarch(game, kingdom)) return;
        if (kingdom.IsAngry || game.Villagers >= MinVillagers) EnvoyBehavior.TrySend(game, kingdom);
    }

    private static bool TryMarch(GameState game, Kingdom kingdom)
    {
        if (game.VassalsOf(kingdom).Count() >= Kingdom.MaxVassals) return false;
        Neighbor capital = game.FindNeighbor(kingdom.CapitalId)!;
        double strength = MarchBehavior.GetStrength(game, kingdom);
        Neighbor? target = game.Vassals.Where(v => v.Battle is null && !v.IsAbandoned && strength >= GetDefense(game, v) * NeededAdvantage).MinBy(v => (NeighborTrade.Distance(v, capital), v.Id));
        if (target is null || !MarchBehavior.TryStart(game, kingdom, target, isWar: false)) return false;
        game.AddNews(new VassalThreatened(capital.Name, target.Name, MarchBehavior.GetDaysLeft(game, kingdom.March!)));
        return true;
    }

    /// <summary>The army has reached your vassal or ally. Your stationed squads join the fight.</summary>
    public static void AttackVillage(GameState game, Kingdom kingdom, March march, Neighbor target)
    {
        bool isAlly = target.Alliance is not null;
        if (!isAlly) MakePeace(game, kingdom, PeaceDaysAfterMarch);
        Neighbor capital = game.FindNeighbor(kingdom.CapitalId)!;
        bool hadHelp = RevoltBehavior.GuardsOf(game, target).Any();
        bool isLost = IsWon(game, MarchBehavior.GetStrength(game, march), GetDefense(game, target));
        MarchBehavior.Suffer(game, march, isLost);
        Suffer(target, isLost ? 2 : 1);
        RevoltBehavior.AfterRaid(game, target, isRepelled: !isLost);
        PleaBehavior.AfterBattle(game, target, kingdom);
        if (isLost)
        {
            if (isAlly) AllianceBehavior.End(game, target, AllianceEnd.Conquered);
            target.Vassalage = null;
            Bind(kingdom, target);
            foreach (Campaign garrison in game.Campaigns.Where(c => c.NeighborId == target.Id && c.State == CampaignState.Camping).ToList()) CampaignBehavior.TryEnd(game, garrison);
        }
        if (isAlly) game.AddNews(isLost ? new KingdomTookVillage(capital.Name, target.Name) : new AllyDefended(capital.Name, target.Name, hadHelp));
        else game.AddNews(isLost ? new VassalTaken(capital.Name, target.Name) : new VassalDefended(capital.Name, target.Name, hadHelp));
    }

    private static double GetDefense(GameState game, Neighbor vassal) => RealmBehavior.GetStrength(vassal) * HomeAdvantage + RevoltBehavior.GetGuardStrength(game, vassal);

    /// <summary>Battles between neighbours are only calculated. Both sides lose people.</summary>
    /// <returns>True if the attacker wins.</returns>
    private static bool Fight(GameState game, double attack, double defense, Neighbor attacker, Neighbor defender)
    {
        bool isWon = IsWon(game, attack, defense);
        Suffer(attacker, isWon ? 1 : 2);
        Suffer(defender, isWon ? 2 : 1);
        return isWon;
    }

    public static bool IsWon(GameState game, double attack, double defense) => attack * (1 - Luck + 2 * Luck * game.Random.Next(1001) / 1000) > defense;

    /// <summary>The village loses people, and a third of its fighters are wounded.</summary>
    public static void Suffer(Neighbor village, int dead)
    {
        int fighters = village.Fighters;
        village.Residents -= Math.Min(dead, Math.Min(fighters, village.Residents - 1));
        village.WoundedFighters += fighters / 3;
    }

    public static void Bind(Kingdom kingdom, Neighbor village)
    {
        village.Fealty = new Fealty { LordId = kingdom.CapitalId, Bond = new Vassalage { Loyalty = RealmBehavior.LoyaltyAfterVictory, Gold = kingdom.Tribute } };
    }

    /// <param name="sparesAllies">Your allies do not come into question.</param>
    private static Neighbor? PickTarget(GameState game, Neighbor capital, double strength, bool sparesAllies) => FreeVillages(game)
        .Where(v => v != capital && v.Battle is null && !(sparesAllies && v.Alliance is not null) && strength >= RealmBehavior.GetStrength(v) * HomeAdvantage * NeededAdvantage)
        .MinBy(v => (NeighborTrade.Distance(v, capital), v.Id));

    private static IEnumerable<Neighbor> FreeVillages(GameState game) =>
        game.Neighbors.Where(n => !n.IsAbandoned && n.Vassalage is null && game.KingdomOf(n) is null);
}
