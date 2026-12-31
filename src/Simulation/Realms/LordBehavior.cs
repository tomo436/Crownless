using Crownless.Simulation.Combat;
using Crownless.Simulation.Economy;
using Crownless.Simulation.Neighbors;
using Crownless.Simulation.People;
using Crownless.Simulation.Time;

namespace Crownless.Simulation.Realms;

/// <summary>Your village as a vassal: tribute to the lord, protection from bandits and the ways to freedom.</summary>
internal static class LordBehavior
{
    // Tribute
    private static readonly Resource[] Taxed = [Resource.Bread, Resource.Meat, Resource.Wood];

    /// <summary>The lord always leaves you this much food.</summary>
    private const float DaysOfFoodLeft = 5;

    // Ransom
    private const int BasePrice = 40;
    private const int PricePerVillager = 3;
    private const int PeaceDaysAfterRansom = GameDate.DaysPerYear;
    private const float FreedomContentment = 10f;

    // Consequences
    private const float SubmissionReputation = -3f;

    /// <summary>Your vassals also see that you had to bow.</summary>
    private const float VassalLoyalty = -10f;

    // Protection
    /// <summary>Share of bandits who still come while the lord guards the roads.</summary>
    public const double RaidShare = 0.6;

    private const int MinGuards = 2;
    private const int MaxGuards = 8;
    private const double GuardShare = 0.4;

    /// <summary>Your village belongs to this kingdom from now on. No other one threatens you any more.</summary>
    public static void Bind(GameState game, Kingdom kingdom, TributeLevel tribute)
    {
        game.Lord = new Lord { KingdomId = kingdom.CapitalId, Tribute = tribute, NextEasingTick = game.Date.Tick + GameDate.TicksPerYear };
        kingdom.IsAngry = false;
        kingdom.Payments = 0;
        kingdom.Delays = 0;
        foreach (Kingdom other in game.Kingdoms)
        {
            if (other.March is { IsWar: false }) MarchBehavior.End(game, other);
        }
        foreach (Neighbor vassal in game.Vassals) vassal.Vassalage!.ChangeLoyalty(VassalLoyalty);
        foreach (Neighbor ally in game.Allies.ToList()) AllianceBehavior.End(game, ally, AllianceEnd.YouHaveLord);
        game.AddNews(new BecameVassal(NameOf(game, kingdom.CapitalId), tribute));
    }

    /// <summary>Voluntarily, so the lord demands less.</summary>
    public static void Submit(GameState game, Kingdom kingdom)
    {
        game.ChangeReputation(SubmissionReputation);
        Bind(game, kingdom, TributeLevel.Low);
    }

    public static void StartDay(GameState game)
    {
        if (game.Lord is not { } lord || game.Date.Tick % GameDate.TicksPerSeason != 0 || game.Date.Season == Season.Winter) return;
        Kingdom kingdom = game.FindKingdom(lord.KingdomId)!;
        // A lord who can no longer raise an army is no longer paid by anyone. One whose army is just away will return.
        if (kingdom.March is null && InvasionBehavior.IsTooWeak(game, kingdom) && !LevyBehavior.LeviesOf(game, game.FindNeighbor(lord.KingdomId)!).Any())
        {
            Free(game, FreedomReason.LordTooWeak);
            return;
        }
        IReadOnlyList<Goods> tribute = GetTribute(game);
        Neighbor capital = game.FindNeighbor(lord.KingdomId)!;
        foreach (Goods goods in tribute)
        {
            game.Stock.TryTake(goods);
            capital.Stock.Add(goods);
        }
        game.AddNews(new TributePaid(capital.Name, tribute));
        if (lord.Tribute <= TributeLevel.Low || game.Date.Tick < lord.NextEasingTick) return;
        lord.Tribute--;
        lord.NextEasingTick = game.Date.Tick + GameDate.TicksPerYear;
        game.AddNews(new TributeEased(capital.Name, lord.Tribute));
    }

    /// <summary>What would be due with today's supplies.</summary>
    public static IReadOnlyList<Goods> GetTribute(GameState game)
    {
        if (game.Lord is not { } lord) return [];
        double share = RealmBehavior.GetGoodsShare(lord.Tribute);
        // Of scarce food the lord takes only what exceeds the need of the next few days.
        double spare = Math.Clamp(1 - DaysOfFoodLeft / Math.Max(0.1, Provisions.DaysOfFood(game)), 0, 1);
        return Taxed.Select(r => new Goods(r, (int)(game.Stock[r] * (r == Resource.Wood ? share : Math.Min(share, spare)))))
            .Append(new Goods(Resource.Gold, (int)(game.Stock[Resource.Gold] * RealmBehavior.GetGoldShare(lord.Tribute))))
            .Where(g => g.Amount > 0).ToList();
    }

    public static int GetPrice(GameState game) => BasePrice + PricePerVillager * game.Villagers;

    public static FreedomProblem CheckRansom(GameState game) => CheckRevolt(game) is not FreedomProblem.None and var problem ? problem
        : game.Stock[Resource.Gold] < GetPrice(game) ? FreedomProblem.NotEnoughGold : FreedomProblem.None;

    public static bool TryRansom(GameState game)
    {
        if (CheckRansom(game) != FreedomProblem.None) return false;
        var price = new Goods(Resource.Gold, GetPrice(game));
        game.Stock.TryTake(price);
        game.FindNeighbor(game.Lord!.KingdomId)!.Stock.Add(price);
        KingdomBehavior.MakePeace(game, game.FindKingdom(game.Lord.KingdomId)!, PeaceDaysAfterRansom);
        Free(game, FreedomReason.Ransom);
        return true;
    }

    public static FreedomProblem CheckRevolt(GameState game) => game.Lord is null ? FreedomProblem.NoLord
        : game.Invasion is not null ? FreedomProblem.ArmyNear : FreedomProblem.None;

    /// <summary>Renounces allegiance. The lord sends an army if there is one left.</summary>
    public static bool TryRevolt(GameState game)
    {
        if (CheckRevolt(game) != FreedomProblem.None) return false;
        Rebel(game, game.FindKingdom(game.Lord!.KingdomId)!);
        return true;
    }

    /// <summary>Attacking one of the lord's villages is also a revolt.</summary>
    public static void Rebel(GameState game, Kingdom kingdom)
    {
        if (game.Lord?.KingdomId != kingdom.CapitalId) return;
        // First the helpers go home, because they count towards the lord's army.
        Release(game);
        MarchBehavior.End(game, kingdom);
        if (InvasionBehavior.IsTooWeak(game, kingdom))
        {
            Celebrate(game, kingdom.CapitalId, FreedomReason.LordTooWeak);
            return;
        }
        game.AddNews(new RoseAgainstLord(NameOf(game, kingdom.CapitalId)));
        if (game.Invasion is null) InvasionBehavior.Prepare(game, kingdom, InvasionBehavior.GetArmySize(game, kingdom, isPunishment: true), isPunishment: true);
    }

    /// <summary>The kingdom has fallen apart.</summary>
    public static void OnFall(GameState game, Kingdom kingdom)
    {
        if (game.Lord?.KingdomId == kingdom.CapitalId) Free(game, FreedomReason.KingdomFell);
    }

    /// <summary>When a raid threatens, the lord sends some fighters. They follow your orders until the danger is over.</summary>
    public static void SendGuards(GameState game)
    {
        if (game.Lord is not { } lord) return;
        Neighbor capital = game.FindNeighbor(lord.KingdomId)!;
        int serving = LevyBehavior.LeviesOf(game, capital).Count();
        int count = Math.Min(Math.Clamp(BanditBehavior.GetRaidSize(game) / 2, MinGuards, MaxGuards) - serving, (int)(capital.Fighters * GuardShare));
        if (count <= 0) return;
        int arrived = LevyBehavior.Call(game, capital, count);
        if (arrived > 0) game.AddNews(new GuardsArrived(capital.Name, arrived));
    }

    /// <summary>Whether fighters of this village are needed right now to protect your village from bandits.</summary>
    public static bool IsGuarding(GameState game, int villageId) => game.Lord?.KingdomId == villageId && game.Camp is { } camp && (camp.IsDemanding || camp.IsRaiding);

    private static void Free(GameState game, FreedomReason reason)
    {
        int kingdomId = game.Lord!.KingdomId;
        Release(game);
        Celebrate(game, kingdomId, reason);
    }

    private static void Celebrate(GameState game, int kingdomId, FreedomReason reason)
    {
        foreach (Resident resident in game.Residents) resident.Contentment = Needs.Clamp(resident.Contentment + FreedomContentment);
        game.AddNews(new BecameFree(NameOf(game, kingdomId), reason));
    }

    /// <summary>The lord's fighters go home immediately before they get caught between the fronts.</summary>
    private static void Release(GameState game)
    {
        game.Lord = null;
        LevyBehavior.Update(game);
    }

    private static string NameOf(GameState game, int villageId) => game.FindNeighbor(villageId)!.Name;
}
