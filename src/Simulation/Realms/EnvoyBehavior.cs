using Crownless.Simulation.Combat;
using Crownless.Simulation.Economy;
using Crownless.Simulation.Neighbors;
using Crownless.Simulation.People;
using Crownless.Simulation.Recruiting;
using Crownless.Simulation.Time;
using Crownless.Simulation.Trade;
using Crownless.Simulation.World;

namespace Crownless.Simulation.Realms;

/// <summary>Envoys of foreign kingdoms: they come to the fire, state their demand and wait for an answer.</summary>
internal static class EnvoyBehavior
{
    private const int StayDays = 2;

    // Distances from the village square in tiles
    private const int MinArrival = 24;
    private const int MaxArrival = 34;

    // Demand, as a share of your supplies
    private const float BaseShare = 0.25f;
    private const float ShareGrowth = 0.1f;
    private const float MaxShare = 0.6f;
    private const float BaseGift = 0.08f;
    private const float GiftGrowth = 0.05f;

    /// <summary>Anyone with less is not worth the journey.</summary>
    private const int NotWorthIt = 100;

    /// <summary>There is nothing to gain from a village that hardly has enough to eat itself.</summary>
    private const float MinDaysOfFood = 5;

    /// <summary>If your village is this much stronger than the army, nobody comes.</summary>
    private const double Deterrence = 1.25;

    private const int PeaceDaysAfterPayment = GameDate.DaysPerYear;
    private const int PeaceDaysAfterGift = 12;
    private const float PaymentReputation = -3f;

    private static readonly Resource[] Demanded = [Resource.Bread, Resource.Meat, Resource.Wood, Resource.Gold];

    public static bool TrySend(GameState game, Kingdom kingdom)
    {
        if (game.IsLost || game.Stock.Contents.Sum(g => g.Amount) < NotWorthIt) return false;
        if (!kingdom.IsAngry && Provisions.DaysOfFood(game) < MinDaysOfFood) return false;
        int size = InvasionBehavior.GetArmySize(game, kingdom);
        if (size < InvasionBehavior.MinSize) return false;
        if (!kingdom.IsAngry && RealmBehavior.GetOwnStrength(game) > InvasionBehavior.GetStrength(game, kingdom, size) * Deterrence) return false;
        // The army has to arrive before winter.
        if (StayDays + InvasionBehavior.DaysUntilArrival(game, kingdom) + StayDays >= CaravanBehavior.DaysUntilWinter(game.Date)) return false;

        IReadOnlyList<Goods> demand = GetGoods(game, Math.Min(MaxShare, BaseShare + ShareGrowth * kingdom.Payments));
        IReadOnlyList<Goods> gift = GetGoods(game, BaseGift + GiftGrowth * kingdom.Delays);
        if (demand.Count == 0 || gift.Count == 0 || StrangerBehavior.FindPlace(game, MinArrival, MaxArrival) is not { } entry) return false;
        var envoy = new Envoy { Person = StartingVillage.CreatePerson(game, entry), KingdomId = kingdom.CapitalId, Demand = demand, Gift = gift, ArmySize = size };
        if (!TryWalkToFire(game, envoy.Person)) return false;
        game.Envoy = envoy;
        return true;
    }

    public static void Advance(GameState game)
    {
        if (game.Envoy is not { } envoy) return;
        Resident person = envoy.Person;
        if (!envoy.IsLeaving && game.FindKingdom(envoy.KingdomId) is null) Leave(game, envoy);
        else if (person.NextTile is not null)
        {
            if (!Movement.Advance(person)) return;
            if (person.NextTile is not null) Movement.BeginStep(game.Map, person);
            else if (envoy.IsLeaving) game.Envoy = null;
            else Arrive(game, envoy);
        }
        else if (envoy.IsLeaving) Leave(game, envoy);
        else if (envoy.IsWaiting)
        {
            if (game.Date.Tick >= envoy.LeavesTick) TryAnswer(game, EnvoyAnswer.Refuse);
        }
        // If the envoy stands still on the way, the path was built over. Without a path to the fire the demand is called out from there.
        else if (!TryWalkToFire(game, person) || person.NextTile is null) Arrive(game, envoy);
    }

    public static bool CanGive(GameState game, IReadOnlyList<Goods> goods) => goods.All(g => game.Stock[g.Resource] >= g.Amount);

    public static bool TryAnswer(GameState game, EnvoyAnswer answer)
    {
        if (game.Envoy is not { IsWaiting: true } envoy || game.FindKingdom(envoy.KingdomId) is not { } kingdom) return false;
        Neighbor capital = game.FindNeighbor(envoy.KingdomId)!;
        if (answer == EnvoyAnswer.Refuse) InvasionBehavior.Prepare(game, kingdom, envoy.ArmySize);
        else if (answer == EnvoyAnswer.Submit) LordBehavior.Submit(game, kingdom);
        else
        {
            IReadOnlyList<Goods> goods = answer == EnvoyAnswer.Pay ? envoy.Demand : envoy.Gift;
            if (!CanGive(game, goods)) return false;
            foreach (Goods item in goods)
            {
                game.Stock.TryTake(item);
                capital.Stock.Add(item);
            }
            if (answer == EnvoyAnswer.Pay)
            {
                kingdom.Payments++;
                kingdom.Delays = 0;
                game.ChangeReputation(PaymentReputation);
            }
            else kingdom.Delays++;
            KingdomBehavior.MakePeace(game, kingdom, answer == EnvoyAnswer.Pay ? PeaceDaysAfterPayment : PeaceDaysAfterGift);
        }
        Leave(game, envoy);
        return true;
    }

    private static void Arrive(GameState game, Envoy envoy)
    {
        ResidentBehavior.Stop(envoy.Person);
        envoy.IsWaiting = true;
        envoy.LeavesTick = game.Date.Tick + StayDays * GameDate.TicksPerDay;
        game.AddNews(new EnvoyArrived(game.FindNeighbor(envoy.KingdomId)!.Name));
    }

    private static void Leave(GameState game, Envoy envoy)
    {
        envoy.IsWaiting = false;
        envoy.IsLeaving = true;
        if (envoy.Person.NextTile is not null) Movement.KeepOnlyCurrentStep(envoy.Person);
        // Without a way out the envoy simply disappears.
        if (StrangerBehavior.FindPlace(game, MinArrival, MaxArrival) is not { } exit || !Movement.TryRedirect(game, envoy.Person, [exit]) || envoy.Person.NextTile is null) game.Envoy = null;
    }

    private static List<Goods> GetGoods(GameState game, float share) =>
        Demanded.Select(r => new Goods(r, (int)(game.Stock[r] * share))).Where(g => g.Amount > 0).ToList();

    private static bool TryWalkToFire(GameState game, Resident person) => Movement.TryStart(game, person,
        game.Map.Structures.Where(s => s.Kind == StructureKind.Campfire).SelectMany(s => s.AccessTiles).ToList());
}
