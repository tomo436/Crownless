using Crownless.Simulation.Combat;
using Crownless.Simulation.Neighbors;
using Crownless.Simulation.People;
using Crownless.Simulation.Time;
using Crownless.Simulation.Trade;

namespace Crownless.Simulation.Realms;

/// <summary>Allies who need your help: their messengers, your answer and what comes of it. All numbers are starting values.</summary>
internal static class PleaBehavior
{
    /// <summary>Bandits are noticed this long before they strike, plus the time your squads need to get there.</summary>
    private const int WarningDays = 4;

    // You came
    private const float HelpedTrust = 25f;
    private const float HelpedRelation = 8f;
    private const float HelpedReputation = 3f;

    /// <summary>The attacking kingdom does not forget that you fought against it.</summary>
    private const float AttackerRelation = -10f;

    /// <summary>The danger passed, but your promise counts.</summary>
    private const float PromisedTrust = 5f;

    // You did not come
    private const float RefusedTrust = -25f;
    private const float RefusedRelation = -8f;
    private const float RefusedReputation = -2f;
    private const float BrokenTrust = -45f;
    private const float BrokenRelation = -15f;
    private const float BrokenReputation = -6f;

    /// <summary>Your squads were still on the way.</summary>
    private const float LateTrust = -10f;

    /// <summary>A messenger sets out to offer you an alliance.</summary>
    public static bool TryOffer(GameState game, Neighbor village) => TrySend(game, village, isOffer: true);

    /// <summary>An ally is about to be raided. It asks for help if there is time for it.</summary>
    /// <returns>False if the raid should take place at once.</returns>
    public static bool TryAnnounceRaid(GameState game, Neighbor village, int strength)
    {
        if (village.Alliance is null) return false;
        int days = WarningDays + NeighborBehavior.GetTravelDays(game, village);
        return days < CaravanBehavior.DaysUntilWinter(game.Date) && TryAsk(game, village, 0, strength, game.Date.Tick + days * GameDate.TicksPerDay);
    }

    /// <summary>An army of this kingdom is gathering against one of your allies.</summary>
    public static void AnnounceArmy(GameState game, Kingdom kingdom, Neighbor village)
    {
        if (village.Alliance is not null) TryAsk(game, village, kingdom.CapitalId, game.CountFighters(kingdom), kingdom.March!.StartsTick);
    }

    /// <summary>Estimated days until the attack.</summary>
    public static int GetDaysLeft(GameState game, Plea plea) =>
        plea.KingdomId == 0 ? game.Date.DaysUntil(plea.StrikesTick) : game.FindKingdom(plea.KingdomId)?.March is { } march ? MarchBehavior.GetDaysLeft(game, march) : 0;

    /// <summary>Whether this village has asked you for help and still needs it.</summary>
    public static bool IsNeeded(GameState game, Neighbor village) => village.Alliance is not null && game.Plea?.VillageId == village.Id;

    public static void StartDay(GameState game)
    {
        if (game.Plea is not { KingdomId: 0 } plea || game.Date.Tick < plea.StrikesTick) return;
        Neighbor village = game.FindNeighbor(plea.VillageId)!;
        if (village.IsAbandoned || village.Battle is not null) CallOff(game, plea);
        else NeighborRaids.Raid(game, village, plea.Strength);
    }

    /// <summary>Once per tick: the way of the messenger and armies that turn back.</summary>
    public static void Advance(GameState game)
    {
        if (game.Plea is { KingdomId: not 0 } plea && !(game.FindKingdom(plea.KingdomId)?.March is { IsReturning: false } march && march.VillageId == plea.VillageId)) CallOff(game, plea);
        if (game.Messenger is not { } messenger) return;
        Neighbor village = game.FindNeighbor(messenger.VillageId)!;
        if (!messenger.IsLeaving && !HasPurpose(game, messenger, village)) Leave(game, messenger);
        HeraldWalk.Result result = HeraldWalk.Advance(game, messenger);
        if (result == HeraldWalk.Result.Arrived) game.AddNews(messenger.IsOffer ? new AllianceOffered(village.Name) : new HelpRequested(village.Name, GetDaysLeft(game, game.Plea!)));
        else if (result == HeraldWalk.Result.OutOfPatience) TryAnswer(game, isYes: false);
        else if (result == HeraldWalk.Result.Gone) game.Messenger = null;
    }

    public static bool TryAnswer(GameState game, bool isYes)
    {
        if (game.Messenger is not { IsWaiting: true } messenger) return false;
        Neighbor village = game.FindNeighbor(messenger.VillageId)!;
        if (!HasPurpose(game, messenger, village)) return false;
        if (messenger.IsOffer)
        {
            if (isYes) AllianceBehavior.Make(game, village);
            else AllianceBehavior.Decline(game, village);
        }
        else if (isYes) game.Plea!.State = PleaState.Promised;
        else Refuse(game, game.Plea!, village);
        Leave(game, messenger);
        return true;
    }

    /// <summary>One of your allies was attacked. Now it shows what your word is worth.</summary>
    public static void AfterBattle(GameState game, Neighbor village, Kingdom? attacker)
    {
        if (village.Alliance is not { } bond) return;
        Plea? plea = game.Plea?.VillageId == village.Id ? game.Plea : null;
        List<Resident> guards = RevoltBehavior.GuardsOf(game, village).ToList();
        if (guards.Count > 0)
        {
            RevoltBehavior.Hurt(game, guards);
            bond.ChangeTrust(HelpedTrust);
            village.ChangeRelation(HelpedRelation);
            game.ChangeReputation(HelpedReputation);
            if (attacker is not null) game.FindNeighbor(attacker.CapitalId)!.ChangeRelation(AttackerRelation);
            game.AddNews(new AllyHelped(village.Name));
        }
        else if (plea is { State: PleaState.Asked }) Refuse(game, plea, village);
        else if (plea is { State: PleaState.Promised })
        {
            bool isLate = game.Campaigns.Any(c => c.NeighborId == village.Id && c.State == CampaignState.Outbound);
            bond.ChangeTrust(isLate ? LateTrust : BrokenTrust);
            if (!isLate)
            {
                village.ChangeRelation(BrokenRelation);
                game.ChangeReputation(BrokenReputation);
            }
            game.AddNews(new AllyLetDown(village.Name, isLate));
        }
        if (plea is not null) game.Plea = null;
        SendHome(game, village);
    }

    private static bool TryAsk(GameState game, Neighbor village, int kingdomId, int strength, long strikesTick)
    {
        // One cry for help at a time. Until then the others get by on their own.
        if (game.Plea is not null || !TrySend(game, village, isOffer: false)) return false;
        game.Plea = new Plea { VillageId = village.Id, KingdomId = kingdomId, Strength = strength, StrikesTick = strikesTick };
        return true;
    }

    private static bool TrySend(GameState game, Neighbor village, bool isOffer)
    {
        if (game.IsLost || game.Messenger is not null || HeraldWalk.TryCreate(game) is not { } person) return false;
        game.Messenger = new Messenger { Person = person, VillageId = village.Id, IsOffer = isOffer };
        return true;
    }

    /// <summary>Whether the matter has not been settled in the meantime.</summary>
    private static bool HasPurpose(GameState game, Messenger messenger, Neighbor village) => messenger.IsOffer
        ? AllianceBehavior.FindObstacle(game, village) == AllianceProblem.None
        : game.Plea is { State: PleaState.Asked } plea && plea.VillageId == village.Id;

    private static void Leave(GameState game, Messenger messenger)
    {
        if (HeraldWalk.Leave(game, messenger) == HeraldWalk.Result.Gone) game.Messenger = null;
    }

    private static void Refuse(GameState game, Plea plea, Neighbor village)
    {
        plea.State = PleaState.Refused;
        village.Alliance!.ChangeTrust(RefusedTrust);
        village.ChangeRelation(RefusedRelation);
        game.ChangeReputation(RefusedReputation);
        game.AddNews(new HelpRefused(village.Name));
    }

    private static void CallOff(GameState game, Plea plea)
    {
        game.Plea = null;
        if (plea.State != PleaState.Promised) return;
        Neighbor village = game.FindNeighbor(plea.VillageId)!;
        village.Alliance?.ChangeTrust(PromisedTrust);
        game.AddNews(new DangerPassed(village.Name));
        SendHome(game, village);
    }

    /// <summary>Your squads have done their duty.</summary>
    private static void SendHome(GameState game, Neighbor village)
    {
        foreach (Campaign campaign in game.Campaigns.Where(c => c.NeighborId == village.Id && c.State != CampaignState.Returning).ToList()) CampaignBehavior.TryEnd(game, campaign);
    }
}
