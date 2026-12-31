using Crownless.Simulation.Combat;
using Crownless.Simulation.Economy;
using Crownless.Simulation.Realms;
using Crownless.Simulation.Time;

namespace Crownless.Simulation.Neighbors;

/// <summary>Bandits raid neighbouring villages too. The fight is only calculated, and weapons in the village's storage matter.</summary>
internal static class NeighborRaids
{
    private const int RaidPercentPerDay = 3;

    /// <summary>While a camp stands in the area, more bands are about.</summary>
    private const int CampPercentPerDay = 2;

    private const int MinStrength = 5;
    private const int StrengthRange = 8;
    private const double StrengthPerArmed = 1.5;
    private const double StrengthPerHead = 0.05;
    private const int GoldPerWeight = 10;

    /// <summary>Whoever is known to be your friend is worth the journey more than others.</summary>
    private const int AllyWeight = 3;

    // Losses
    private const double LostGold = 0.4;
    private const double LostFood = 0.25;
    private const double LostGoods = 0.2;
    private const int StrengthPerDead = 6;
    private const int DiesInDefensePercent = 30;
    private const float LostMood = 20;

    public static void StartDay(GameState game)
    {
        if (game.Date.Year < BanditBehavior.FirstYear || game.Date.Season == Season.Winter) return;
        if (game.Random.Next(100) >= RaidPercentPerDay + (game.Camp is null ? 0 : CampPercentPerDay)) return;
        if (PickVictim(game) is not { } victim) return;
        int strength = MinStrength + (int)(game.Date.Year - BanditBehavior.FirstYear) + game.Random.Next(StrengthRange);
        if (!PleaBehavior.TryAnnounceRaid(game, victim, strength)) Raid(game, victim, strength);
    }

    /// <summary>How strongly a village defends itself. More weapons than fighters are of no use.</summary>
    internal static double GetDefense(Neighbor village)
    {
        int armed = Math.Min(village.Stock[Resource.Swords] + village.Stock[Resource.Bows], village.Residents / Neighbor.ResidentsPerFighter);
        return armed * StrengthPerArmed + village.Residents * StrengthPerHead;
    }

    internal static void Raid(GameState game, Neighbor village, int strength)
    {
        village.LastRaidTick = game.Date.Tick;
        double guard = RevoltBehavior.GetGuardStrength(game, village);
        bool isRepelled = GetDefense(village) + guard + KingdomBehavior.GetHelp(game, village) >= strength;
        int dead = isRepelled ? (game.Random.Next(100) < DiesInDefensePercent ? 1 : 0) : 1 + strength / StrengthPerDead;
        dead = Math.Min(dead, village.Residents - 1);
        village.Residents -= dead;
        if (!isRepelled)
        {
            foreach (Goods goods in village.Stock.Contents)
            {
                double share = goods.Resource switch
                {
                    Resource.Gold => LostGold,
                    Resource.Grain or Resource.Bread or Resource.Meat => LostFood,
                    _ => LostGoods,
                };
                village.Stock[goods.Resource] -= NeighborEconomy.Round(goods.Amount * share, game.Random);
            }
            village.Mood = Math.Max(0, village.Mood - LostMood);
        }
        game.AddNews(new NeighborRaided(village.Name, isRepelled, dead, HadHelp: guard > 0));
        RevoltBehavior.AfterRaid(game, village, isRepelled);
        KingdomBehavior.AfterRaid(village, isRepelled);
        PleaBehavior.AfterBattle(game, village, attacker: null);
    }

    /// <summary>Preferably large and rich villages.</summary>
    private static Neighbor? PickVictim(GameState game)
    {
        List<Neighbor> villages = game.Neighbors.Where(n => !n.IsAbandoned).ToList();
        if (villages.Count == 0) return null;
        int left = game.Random.Next(villages.Sum(GetWeight));
        return villages.First(v => (left -= GetWeight(v)) < 0);
    }

    private static int GetWeight(Neighbor village) => (village.Residents + village.Stock[Resource.Gold] / GoldPerWeight) * (village.Alliance is null ? 1 : AllyWeight);
}
