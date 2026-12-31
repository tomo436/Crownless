using Crownless.Simulation.Combat;
using Crownless.Simulation.Neighbors;
using Crownless.Simulation.Time;

namespace Crownless.Simulation.Realms;

/// <summary>Alliances: negotiating, help for you, breaking and kingdoms that join forces against a stronger one. All numbers are starting values.</summary>
internal static class AllianceBehavior
{
    // Consent, in percentage points
    private const int BaseChance = -10;
    private const float ChancePerRelation = 0.8f;
    private const float ChancePerReputation = 0.4f;
    private const int ChancePerCharisma = 2;
    private const int EnemyBonus = 15;

    /// <summary>For a kingdom at war an ally is worth even more.</summary>
    private const int WarBonus = 30;
    private const int TradeBonus = 10;
    private const int MinChance = 5;
    private const int MaxChance = 90;
    private const float RefusedRelation = -2f;

    // Trust
    private const float StartingTrust = 50f;
    private const float TrustPerYear = 10f;
    private const float TrustPerHelp = -4f;

    /// <summary>Below this an ally ends the alliance even if it trusts you.</summary>
    private const float MinRelation = 30f;

    // Breaking
    private const float BrokenRelation = -25f;
    public const float BrokenReputation = -6f;
    private const float BrokenTrustOfOthers = -10f;

    // Help for you
    private const double HelperShare = 0.4;
    private const int MinHelpers = 2;
    private const int MaxHelpers = 6;

    /// <summary>Every ally sends one person for this many enemies.</summary>
    private const int EnemiesPerHelper = 3;

    // Offers
    private const int KingdomOfferPercentPerDay = 4;
    private const int VillageOfferPercentPerDay = 1;
    private const float KingdomOffersFrom = 40f;
    private const float VillageOffersFrom = 70f;
    private const float DeclinedRelation = -3f;

    // Pact of the kingdoms
    private const int PactPercentPerDay = 5;

    /// <summary>Whoever is this many times stronger than the others makes them join forces.</summary>
    private const double Dominance = 1.3;
    private const double VassalShare = 0.5;

    public static void StartDay(GameState game)
    {
        foreach (Neighbor ally in game.Allies.ToList())
        {
            Alliance bond = ally.Alliance!;
            bond.ChangeTrust(TrustPerYear / GameDate.DaysPerYear);
            if (ally.IsAbandoned) End(game, ally, AllianceEnd.Abandoned);
            else if (ally.Fealty is not null) End(game, ally, AllianceEnd.Conquered);
            else if (bond.Trust < Alliance.EndsBelow || ally.Relation < MinRelation) End(game, ally, AllianceEnd.Distrust);
        }
        if (game.Date.Season == Season.Winter || game.Date.Tick < game.TruceTick) return;
        UpdatePact(game);
        if (game.Messenger is null && game.Plea is null && FindSuitor(game) is { } suitor) PleaBehavior.TryOffer(game, suitor);
    }

    /// <summary>Good relations, a common enemy and trade help.</summary>
    public static AllianceInterest GetInterest(GameState game, Neighbor village)
    {
        int relation = (int)((village.Relation - Neighbor.StartingRelation) * ChancePerRelation);
        int reputation = (int)((game.Reputation - GameState.StartingReputation) * ChancePerReputation);
        int charisma = ChancePerCharisma * (game.Leader?.Charisma ?? 0);
        bool isAtWar = game.FindKingdom(village.Id) is { } kingdom && game.WarOf(kingdom) is not null;
        int enemy = isAtWar ? WarBonus : game.Kingdoms.Any(k => k.CapitalId != village.Id && !IsAllied(game, k)) ? EnemyBonus : 0;
        int trade = village.LastVisit is { } visit && game.Date.Tick - visit.Tick <= GameDate.TicksPerYear ? TradeBonus : 0;
        int chance = BaseChance + relation + reputation + charisma + enemy + trade;
        bool isPossible = game.Leader is not null && !village.IsHostile && chance >= MinChance && FindObstacle(game, village) == AllianceProblem.None;
        return new AllianceInterest(relation, reputation, charisma, enemy, trade, isPossible ? Math.Min(chance, MaxChance) : 0);
    }

    public static AllianceProblem Check(GameState game, Neighbor village)
    {
        if (FindObstacle(game, village) is not AllianceProblem.None and var problem) return problem;
        if (game.Date.Tick < village.NextTalkTick) return AllianceProblem.TooSoon;
        if (GetInterest(game, village).Chance == 0) return AllianceProblem.Hopeless;
        return game.Leader is { } leader && NeighborBehavior.IsVisiting(village, leader.Tile) ? AllianceProblem.None : AllianceProblem.LeaderAway;
    }

    /// <summary>What rules out an alliance no matter how well you negotiate.</summary>
    public static AllianceProblem FindObstacle(GameState game, Neighbor village)
    {
        if (village.Alliance is not null) return AllianceProblem.AlreadyAllied;
        if (village.Vassalage is not null) return AllianceProblem.OwnVassal;
        if (village.IsAbandoned || village.Battle is not null) return AllianceProblem.NoOneToTalk;
        if (game.Lord is not null) return AllianceProblem.YouHaveLord;
        if (village.Fealty is not null) return AllianceProblem.HasLord;
        if (game.FindKingdom(village.Id) is { } kingdom)
        {
            if (kingdom.IsAngry || kingdom.March is { IsWar: false } || game.Envoy?.KingdomId == village.Id || game.Invasion?.KingdomId == village.Id) return AllianceProblem.Quarrel;
            if (HasKingdom(game)) return AllianceProblem.OtherKingdom;
        }
        return game.Allies.Count() >= Alliance.MaxCount ? AllianceProblem.TooMany : AllianceProblem.None;
    }

    /// <returns>True if the village is now your ally.</returns>
    public static bool TryNegotiate(GameState game, Neighbor village)
    {
        if (Check(game, village) != AllianceProblem.None) return false;
        if (game.Random.Next(100) < GetInterest(game, village).Chance)
        {
            Make(game, village);
            return true;
        }
        PutOff(game, village, RefusedRelation);
        return false;
    }

    public static void Make(GameState game, Neighbor village)
    {
        village.Alliance = new Alliance { Trust = StartingTrust };
        if (game.FindKingdom(village.Id) is { } kingdom)
        {
            kingdom.Payments = kingdom.Delays = 0;
            EndPact(game);
        }
        game.AddNews(new AllianceMade(village.Name));
    }

    /// <summary>You declined an offer of an alliance.</summary>
    public static void Decline(GameState game, Neighbor village) => PutOff(game, village, DeclinedRelation);

    /// <summary>You go back on your word. That gets around.</summary>
    public static bool TryBreak(GameState game, Neighbor village)
    {
        if (village.Alliance is null) return false;
        End(game, village, AllianceEnd.Broken);
        PutOff(game, village, BrokenRelation);
        game.ChangeReputation(BrokenReputation);
        foreach (Neighbor other in game.Allies) other.Alliance!.ChangeTrust(BrokenTrustOfOthers);
        return true;
    }

    /// <summary>Helpers go home on their own, and there is nothing left to promise.</summary>
    public static void End(GameState game, Neighbor village, AllianceEnd reason)
    {
        Dissolve(game, village);
        game.AddNews(new AllianceEnded(village.Name, reason));
    }

    /// <summary>Without a message, for example because the village belongs to you from now on.</summary>
    public static void Dissolve(GameState game, Neighbor village)
    {
        village.Alliance = null;
        if (game.Plea?.VillageId == village.Id) game.Plea = null;
    }

    public static bool IsAllied(GameState game, Kingdom kingdom) => game.FindNeighbor(kingdom.CapitalId)!.Alliance is not null;

    /// <summary>Whether you are allied with a kingdom.</summary>
    public static bool HasKingdom(GameState game) => game.Kingdoms.Any(k => IsAllied(game, k));

    /// <summary>When danger threatens, every ally sends some fighters. They follow your orders until it is over.</summary>
    /// <param name="enemies">The greater the danger, the more come.</param>
    public static void SendHelp(GameState game, int enemies)
    {
        int needed = Math.Clamp(enemies / EnemiesPerHelper, MinHelpers, MaxHelpers);
        foreach (Neighbor ally in game.Allies.ToList())
        {
            // Anyone in danger needs their own people.
            if (ally.Alliance!.Trust < Alliance.HelpsFrom || ally.Battle is not null || game.Plea?.VillageId == ally.Id || LevyBehavior.LeviesOf(game, ally).Any()) continue;
            int arrived = LevyBehavior.Call(game, ally, Math.Min(needed, (int)(ally.Fighters * HelperShare)));
            if (arrived == 0) continue;
            ally.Alliance.ChangeTrust(TrustPerHelp);
            game.AddNews(new AlliesArrived(ally.Name, arrived));
        }
    }

    /// <summary>Whether fighters of this ally are needed in your village right now.</summary>
    public static bool IsHelping(GameState game, Neighbor village) => village.Alliance is not null
        && (game.Camp is { IsDemanding: true } or { IsRaiding: true } || game.Invasion is { State: InvasionState.Marching or InvasionState.Attacking });

    /// <summary>The other member of the pact against you, or null.</summary>
    public static Kingdom? PartnerOf(GameState game, Kingdom kingdom) => game.HasPact ? game.Kingdoms.FirstOrDefault(k => k != kingdom) : null;

    public static void EndPact(GameState game)
    {
        if (!game.HasPact) return;
        game.HasPact = false;
        game.AddNews(new KingdomsParted(NameOf(game, game.Kingdoms[0]), NameOf(game, game.Kingdoms[^1])));
    }

    /// <summary>Fighting strength of your village and part of your vassals', comparable with that of a foreign kingdom.</summary>
    public static double GetOwnPower(GameState game) => RealmBehavior.GetOwnStrength(game) + game.Vassals.Sum(RealmBehavior.GetStrength) * VassalShare;

    /// <summary>If your realm outgrows both kingdoms, they stand together against you.</summary>
    private static void UpdatePact(GameState game)
    {
        double strongest = game.Kingdoms.Select(k => KingdomBehavior.GetStrength(game, k)).DefaultIfEmpty().Max(), own = GetOwnPower(game);
        bool isPossible = game.Kingdoms.Count == Kingdom.MaxCount && game.Lord is null && !HasKingdom(game) && game.Wars.Count == 0;
        if (game.HasPact)
        {
            if (!isPossible || own < strongest) EndPact(game);
            return;
        }
        if (!isPossible || !game.Vassals.Any() || own < strongest * Dominance || game.Random.Next(100) >= PactPercentPerDay) return;
        game.HasPact = true;
        game.AddNews(new KingdomsAllied(NameOf(game, game.Kingdoms[0]), NameOf(game, game.Kingdoms[^1])));
    }

    /// <summary>The weaker kingdom looks for help against the stronger one, and good friends do so against any kingdom.</summary>
    private static Neighbor? FindSuitor(GameState game)
    {
        if (game.Lord is not null || game.Kingdoms.Where(k => !IsAllied(game, k)).MaxBy(k => (KingdomBehavior.GetStrength(game, k), k.CapitalId)) is not { } strongest) return null;
        if (!game.HasPact && game.Kingdoms.FirstOrDefault(k => k != strongest) is { } weaker && game.FindNeighbor(weaker.CapitalId)! is var capital
            && capital.Relation >= KingdomOffersFrom && IsReady(game, capital) && KingdomBehavior.GetStrength(game, strongest) >= KingdomBehavior.GetStrength(game, weaker) * Dominance)
        {
            return game.Random.Next(100) < KingdomOfferPercentPerDay ? capital : null;
        }
        Neighbor? friend = game.Neighbors.Where(n => n.Relation >= VillageOffersFrom && game.FindKingdom(n.Id) is null && IsReady(game, n)).MaxBy(n => (n.Relation, n.Id));
        return friend is not null && game.Random.Next(100) < VillageOfferPercentPerDay ? friend : null;
    }

    private static bool IsReady(GameState game, Neighbor village) => game.Date.Tick >= village.NextTalkTick && FindObstacle(game, village) == AllianceProblem.None;

    private static void PutOff(GameState game, Neighbor village, float relation)
    {
        village.NextTalkTick = game.Date.Tick + RealmBehavior.DaysBetweenTalks * GameDate.TicksPerDay;
        village.ChangeRelation(relation);
    }

    private static string NameOf(GameState game, Kingdom kingdom) => game.FindNeighbor(kingdom.CapitalId)!.Name;
}
