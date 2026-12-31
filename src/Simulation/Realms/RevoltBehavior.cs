using Crownless.Simulation.Combat;
using Crownless.Simulation.Neighbors;
using Crownless.Simulation.People;
using Crownless.Simulation.Time;

namespace Crownless.Simulation.Realms;

/// <summary>Unrest among the vassals: refused tribute, revolts and the squads that prevent them.</summary>
internal static class RevoltBehavior
{
    private const int RevoltPercentPerDay = 10;

    /// <summary>Even many guards cannot rule out a revolt entirely.</summary>
    private const int MinRevoltPercentPerDay = 2;

    // Consequences
    private const float FreedRelation = -20f;
    private const float CrushedRelation = -10f;

    /// <summary>When one village frees itself, the other vassals become bolder too.</summary>
    private const float FreedLoyaltyOfOthers = -5f;

    // Protection during raids
    private const double GuardPerSoldier = 2;
    private const double GuardPerOther = 0.75;
    private const int GuardHitPercent = 25;
    private const int MinHit = 20;
    private const int HitRange = 50;
    private const float ProtectedLoyalty = 5f;
    private const float UnprotectedLoyalty = -5f;

    public static void StartDay(GameState game, Neighbor village)
    {
        if (village.Vassalage is not { } bond) return;
        if (bond.Unrest > bond.KnownUnrest) game.AddNews(new VassalUnrest(village.Name, bond.Unrest));
        bond.KnownUnrest = bond.Unrest;
        int chance = GetChance(game, village);
        if (chance > 0 && game.Date.Season != Season.Winter && game.Random.Next(100) < chance) Revolt(game, village);
    }

    /// <summary>How likely a vassal is to rise up on any one day, in percent. In winter it waits.</summary>
    public static int GetChance(GameState game, Neighbor village)
    {
        if (village.Vassalage is not { Unrest: Unrest.Rebellious } || village.Battle is not null) return 0;
        double guarded = GetGuardStrength(game, village) / Math.Max(1, RealmBehavior.GetStrength(village));
        return Math.Max(MinRevoltPercentPerDay, (int)(RevoltPercentPerDay * (1 - guarded)));
    }

    /// <summary>Healthy people you have stationed in this village.</summary>
    public static IEnumerable<Resident> GuardsOf(GameState game, Neighbor village) =>
        village is { Vassalage: null, Alliance: null } ? [] : game.Residents.Where(r => r.SquadId != 0 && game.FindCampaign(r.CampaignId) is { State: CampaignState.Camping } campaign && campaign.NeighborId == village.Id);

    public static double GetGuardStrength(GameState game, Neighbor village) => GuardsOf(game, village).Sum(g => g.IsTrainedSoldier ? GuardPerSoldier : GuardPerOther);

    /// <summary>Bandits have raided a vassal. It expects protection from its lord.</summary>
    public static void AfterRaid(GameState game, Neighbor village, bool isRepelled)
    {
        if (village.Vassalage is not { } bond) return;
        List<Resident> guards = GuardsOf(game, village).ToList();
        if (guards.Count == 0)
        {
            if (!isRepelled) bond.ChangeLoyalty(UnprotectedLoyalty);
            return;
        }
        // Even those who lose have stood by the village.
        if (isRepelled) bond.ChangeLoyalty(ProtectedLoyalty);
        Hurt(game, guards);
    }

    /// <summary>Some of the guards are hit in the fight.</summary>
    public static void Hurt(GameState game, List<Resident> guards)
    {
        foreach (Resident guard in guards)
        {
            if (game.Random.Next(100) >= GuardHitPercent) continue;
            guard.Health = Math.Max(1, guard.Health - MinHit - game.Random.Next(HitRange));
            if (guard.Health < Fighting.WoundedBelow) Fighting.Wound(game, guard);
        }
    }

    /// <summary>The village attacks your squads, or is free immediately without them.</summary>
    public static void Revolt(GameState game, Neighbor village)
    {
        // Its own people change sides before it starts.
        LevyBehavior.Desert(game, village);
        Campaign? garrison = game.Campaigns.FirstOrDefault(c => c.NeighborId == village.Id && c.State == CampaignState.Camping
            && game.Squads.Any(s => s.CampaignId == c.Id && !s.IsRouted));
        if (garrison is null) Free(game, village, captured: 0);
        else BattleBehavior.StartRevolt(game, garrison, village);
    }

    public static void Free(GameState game, Neighbor village, int captured)
    {
        village.Vassalage = null;
        village.NextTalkTick = game.Date.Tick + RealmBehavior.DaysBetweenTalks * GameDate.TicksPerDay;
        village.ChangeRelation(FreedRelation);
        foreach (Neighbor other in game.Vassals) other.Vassalage!.ChangeLoyalty(FreedLoyaltyOfOthers);
        game.AddNews(new VassalFreed(village.Name, captured));
    }

    public static void Crush(GameState game, Neighbor village)
    {
        village.Vassalage!.Loyalty = RealmBehavior.LoyaltyAfterVictory;
        village.ChangeRelation(CrushedRelation);
        game.AddNews(new RevoltCrushed(village.Name));
    }
}
