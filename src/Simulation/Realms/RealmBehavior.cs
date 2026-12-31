using Crownless.Simulation.Combat;
using Crownless.Simulation.Economy;
using Crownless.Simulation.Neighbors;
using Crownless.Simulation.People;
using Crownless.Simulation.Time;

namespace Crownless.Simulation.Realms;

/// <summary>Subjugation, tribute and loyalty. All numbers are starting values open to balancing.</summary>
internal static class RealmBehavior
{
    // Consent, in percentage points
    private const int BaseChance = -15;
    private const float ChancePerRelation = 0.8f;
    private const float ChancePerReputation = 0.4f;
    private const int ChancePerCharisma = 2;
    private const double ChancePerStrength = 15;
    private const int MaxStrengthBonus = 30;
    private const int HungerBonus = 20;
    private const int RaidBonus = 15;
    private const int RememberRaidDays = 20;
    private const int MinChance = 5;
    private const int MaxChance = 90;
    private const float RefusedRelation = -3f;
    public const int DaysBetweenTalks = 20;

    // Strength
    private const double StrengthPerSoldier = 2;
    private const double StrengthPerArmed = 0.5;

    // Loyalty
    public const float LoyaltyAfterVictory = 30f;
    public const float LoyaltyAfterConsent = 60f;
    private const float LoyaltyPerYear = 10f;
    private const float HungryLoyaltyPerYear = -20f;

    /// <summary>Share of the points a gift earns for the relationship.</summary>
    public const float GiftLoyalty = 0.5f;

    // Releasing
    private const float ReleaseReputation = 2f;
    private const float ReleaseRelation = 10f;

    private const string FallbackName = "Kronheim";

    /// <summary>A defeated village has to comply.</summary>
    public static void Subjugate(GameState game, Neighbor village)
    {
        Bind(game, village, LoyaltyAfterVictory);
        game.AddNews(new VillageSubjugated(village.Name));
    }

    /// <summary>Relationship and reputation count, plus your strength and the hardship of the village.</summary>
    public static Consent GetConsent(GameState game, Neighbor village)
    {
        int relation = (int)((village.Relation - Neighbor.StartingRelation) * ChancePerRelation);
        int reputation = (int)((game.Reputation - GameState.StartingReputation) * ChancePerReputation);
        int charisma = ChancePerCharisma * (game.Leader?.Charisma ?? 0);
        int strength = (int)Math.Clamp((GetOwnStrength(game) / Math.Max(1, GetStrength(village)) - 1) * ChancePerStrength, -MaxStrengthBonus, MaxStrengthBonus);
        bool wasRaided = village.LastRaidTick is { } raid && game.Date.Tick - raid <= RememberRaidDays * GameDate.TicksPerDay;
        int need = (village.IsHungry ? HungerBonus : 0) + (wasRaided ? RaidBonus : 0);
        int chance = BaseChance + relation + reputation + charisma + strength + need;
        bool isPossible = game.Leader is not null && !village.IsAbandoned && village.Vassalage is null && !KingdomBehavior.IsLoyal(game, village) && !village.IsHostile && chance >= MinChance;
        return new Consent(relation, reputation, charisma, strength, need, isPossible ? Math.Min(chance, MaxChance) : 0);
    }

    public static NegotiationProblem CheckNegotiation(GameState game, Neighbor village)
    {
        if (village.Vassalage is not null) return NegotiationProblem.AlreadyVassal;
        if (village.IsAbandoned || village.Battle is not null) return NegotiationProblem.NoOneToTalk;
        if (KingdomBehavior.IsLoyal(game, village)) return NegotiationProblem.HasLord;
        if (game.Date.Tick < village.NextTalkTick) return NegotiationProblem.TooSoon;
        if (GetConsent(game, village).Chance == 0) return NegotiationProblem.Hopeless;
        return game.Leader is { } leader && NeighborBehavior.IsVisiting(village, leader.Tile) ? NegotiationProblem.None : NegotiationProblem.LeaderAway;
    }

    /// <returns>True if the village is now your vassal.</returns>
    public static bool TryNegotiate(GameState game, Neighbor village)
    {
        if (CheckNegotiation(game, village) != NegotiationProblem.None) return false;
        if (game.Random.Next(100) >= GetConsent(game, village).Chance)
        {
            village.NextTalkTick = game.Date.Tick + DaysBetweenTalks * GameDate.TicksPerDay;
            village.ChangeRelation(RefusedRelation);
            return false;
        }
        Bind(game, village, LoyaltyAfterConsent);
        game.AddNews(new VillageJoined(village.Name));
        return true;
    }

    /// <summary>Releases a vassal into freedom.</summary>
    public static bool TryRelease(GameState game, Neighbor village)
    {
        if (village.Vassalage is null || village.Battle is not null) return false;
        village.Vassalage = null;
        village.NextTalkTick = game.Date.Tick + DaysBetweenTalks * GameDate.TicksPerDay;
        village.ChangeRelation(ReleaseRelation);
        game.ChangeReputation(ReleaseReputation);
        return true;
    }

    /// <summary>A new village that belongs to you from the start. It pays nothing until you decide otherwise.</summary>
    public static void Adopt(GameState game, Neighbor village, float loyalty)
    {
        Bind(game, village, loyalty);
        village.Vassalage!.Gold = village.Vassalage.Goods = TributeLevel.None;
    }

    public static bool TryRename(GameState game, string name, int color)
    {
        name = name.Trim();
        if (game.Realm is not { } realm || name.Length is 0 or > Realm.MaxNameLength || color is < 0 or >= Realm.Colors) return false;
        realm.Name = name;
        realm.Color = color;
        return true;
    }

    public static void StartDay(GameState game)
    {
        List<Neighbor> payers = [];
        foreach (Neighbor village in game.Neighbors)
        {
            if (village.Vassalage is not { } bond) continue;
            if (village.IsAbandoned)
            {
                village.Vassalage = null;
                continue;
            }
            bond.ChangeLoyalty(GetLoyaltyPerYear(village) / GameDate.DaysPerYear);
            RevoltBehavior.StartDay(game, village);
            if (village.Vassalage is not null) payers.Add(village);
        }
        // A revolt also encourages the others, so payment happens only afterwards.
        if (game.Date.Tick % GameDate.TicksPerSeason == 0 && game.Date.Season != Season.Winter) Collect(game, payers);
        // A vassal reports on its supplies every day.
        foreach (Neighbor village in payers) NeighborBehavior.Remember(game, village);
    }

    /// <summary>How loyalty changes within a year if everything stays as it is.</summary>
    public static float GetLoyaltyPerYear(Neighbor village) => village.Vassalage is { } bond ? GetLoyaltyPerYear(village, bond) : 0;

    /// <summary>Also applies to vassals of foreign kingdoms.</summary>
    public static float GetLoyaltyPerYear(Neighbor village, Vassalage bond) => LoyaltyPerYear - GetBurden(bond.Gold) - GetBurden(bond.Goods) - GetBurden(bond.Troops) + (village.IsHungry ? HungryLoyaltyPerYear : 0);

    /// <summary>What the village would have to pay with today's supplies.</summary>
    public static IReadOnlyList<Goods> GetTribute(Neighbor village) => village.Vassalage is { } bond ? GetTribute(village, bond) : [];

    public static IReadOnlyList<Goods> GetTribute(Neighbor village, Vassalage bond)
    {
        double share = GetGoodsShare(bond.Goods);
        return village.Wares.Sells.Where(r => r != Resource.Gold).Select(r => new Goods(r, (int)(village.Stock[r] * share)))
            .Append(new Goods(Resource.Gold, (int)(village.Stock[Resource.Gold] * GetGoldShare(bond.Gold))))
            .Where(g => g.Amount > 0).OrderBy(g => g.Resource).ToList();
    }

    /// <summary>Payment is due at the start of spring, summer and autumn.</summary>
    public static int DaysUntilTribute(GameDate date)
    {
        long next = (date.Tick / GameDate.TicksPerSeason + 1) * GameDate.TicksPerSeason;
        if (new GameDate(next).Season == Season.Winter) next += GameDate.TicksPerSeason;
        return date.DaysUntil(next);
    }

    private static void Bind(GameState game, Neighbor village, float loyalty)
    {
        KingdomBehavior.Lose(game, village);
        AllianceBehavior.Dissolve(game, village);
        village.Vassalage = new Vassalage { Loyalty = loyalty };
        CaptiveBehavior.MakePeace(game, village);
        NeighborBehavior.Remember(game, village);
        if (game.Realm is not null) return;
        game.Realm = new Realm { Name = NeighborPlacer.FindFreeName(game) ?? FallbackName };
        game.AddNews(new RealmFounded(game.Realm.Name));
    }

    private static void Collect(GameState game, List<Neighbor> payers)
    {
        List<Neighbor> refusing = payers.Where(p => p.Vassalage!.Unrest != Unrest.None || p.Battle is not null).ToList();
        payers = payers.Except(refusing).ToList();
        if (refusing.Count > 0) game.AddNews(new TributeRefused(refusing.Select(v => v.Name).ToList()));
        foreach (Neighbor village in payers) LevyBehavior.Muster(game, village);
        var total = new Stock();
        List<string> names = [];
        foreach (Neighbor village in payers)
        {
            IReadOnlyList<Goods> tribute = GetTribute(village);
            if (tribute.Count == 0) continue;
            names.Add(village.Name);
            foreach (Goods goods in tribute)
            {
                village.Stock.TryTake(goods);
                game.Stock.Add(goods);
                total.Add(goods);
            }
        }
        if (names.Count > 0) game.AddNews(new TributeReceived(names, total.Contents));
    }

    /// <summary>Soldiers count double, of the other healthy people only one in four, as in any village.</summary>
    public static double GetOwnStrength(GameState game)
    {
        int soldiers = game.Residents.Count(r => r is { IsFit: true, IsTrainedSoldier: true });
        int others = game.Residents.Count(r => r is { IsFit: true, IsChild: false, IsTrainedSoldier: false });
        return soldiers * StrengthPerSoldier + others / (double)Neighbor.ResidentsPerFighter;
    }

    public static double GetStrength(Neighbor village) => GetStrength(village.Fighters, village.Stock[Resource.Swords] + village.Stock[Resource.Bows]);

    public static double GetStrength(int fighters, int weapons) => fighters + Math.Min(fighters, weapons) * StrengthPerArmed;

    public static double GetGoldShare(TributeLevel level) => level switch
    {
        TributeLevel.Low => 0.1,
        TributeLevel.Medium => 0.2,
        TributeLevel.High => 0.4,
        _ => 0,
    };

    public static double GetGoodsShare(TributeLevel level) => level switch
    {
        TributeLevel.Low => 0.08,
        TributeLevel.Medium => 0.16,
        TributeLevel.High => 0.3,
        _ => 0,
    };

    /// <summary>Loyalty a tribute costs per year.</summary>
    private static float GetBurden(TributeLevel level) => level switch
    {
        TributeLevel.Low => 4,
        TributeLevel.Medium => 9,
        TributeLevel.High => 15,
        _ => 0,
    };
}
