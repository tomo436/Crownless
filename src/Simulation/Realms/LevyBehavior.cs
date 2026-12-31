using Crownless.Simulation.Combat;
using Crownless.Simulation.Economy;
using Crownless.Simulation.Neighbors;
using Crownless.Simulation.People;
using Crownless.Simulation.Recruiting;
using Crownless.Simulation.Time;
using Crownless.Simulation.World;

namespace Crownless.Simulation.Realms;

/// <summary>People from other villages who eat with you and follow your orders: troops as tribute from spring to autumn, help from your lord against bandits, or help from allies.</summary>
internal static class LevyBehavior
{
    /// <summary>At least this many stay at home.</summary>
    private const int MinStaying = 8;

    // Distances from the village square in tiles
    private const int MinArrival = 24;
    private const int MaxArrival = 34;

    // The village resents losses.
    private const float FallenLoyalty = -4f;
    private const float FallenRelation = -2f;
    private const float FallenTrust = -3f;

    public static IEnumerable<Resident> LeviesOf(GameState game, Neighbor village) => game.Residents.Where(r => r.LevyOf == village.Id);

    /// <summary>Number of people who serve you once the village pays the next time.</summary>
    public static int GetSize(GameState game, Neighbor village)
    {
        double share = village.Vassalage?.Troops switch
        {
            TributeLevel.Low => 0.05,
            TributeLevel.Medium => 0.1,
            TributeLevel.High => 0.15,
            _ => 0,
        };
        if (share == 0) return 0;
        int serving = LeviesOf(game, village).Count(), all = village.Residents + serving;
        int size = Math.Clamp((int)Math.Round(all * share), 1, Squad.MaxMembers);
        return Math.Max(0, Math.Min(size, all - MinStaying));
    }

    /// <summary>Sends new people or calls surplus ones home until the number is right.</summary>
    public static void Muster(GameState game, Neighbor village)
    {
        List<Resident> serving = LeviesOf(game, village).ToList();
        int missing = GetSize(game, village) - serving.Count, arrived = Call(game, village, missing);
        if (arrived > 0) game.AddNews(new LevyArrived(village.Name, arrived));
        SendHome(game, village, serving.Where(IsFree).Take(Math.Max(0, -missing)).ToList());
    }

    /// <summary>Brings people of a village to you with their weapons.</summary>
    /// <returns>How many came.</returns>
    public static int Call(GameState game, Neighbor village, int count)
    {
        int arrived = 0;
        for (; arrived < count; arrived++)
        {
            if (StrangerBehavior.FindPlace(game, MinArrival, MaxArrival) is not { } entry) break;
            Resident levy = StartingVillage.CreatePerson(game, entry);
            levy.LevyOf = village.Id;
            levy.Weapon = village.Stock.TryTake(new Goods(Resource.Swords, 1)) ? Weapon.Sword
                : village.Stock.TryTake(new Goods(Resource.Bows, 1)) ? Weapon.Bow : Weapon.None;
            village.Residents--;
            game.AddResident(levy);
            SquadBehavior.JoinLevy(game, levy);
        }
        return arrived;
    }

    /// <summary>Every few ticks: the recovered return to their squad, and those who no longer have to serve go home.</summary>
    public static void Update(GameState game)
    {
        List<Resident> levies = game.Residents.Where(r => r.IsLevy && IsFree(r)).ToList();
        foreach (IGrouping<int, Resident> group in levies.GroupBy(l => l.LevyOf))
        {
            Neighbor village = game.FindNeighbor(group.Key)!;
            if (village.IsAbandoned) Settle(game, village, group.ToList());
            else if (!LordBehavior.IsGuarding(game, village.Id) && !AllianceBehavior.IsHelping(game, village) && (village.Vassalage is null || game.Date.Season == Season.Winter)) SendHome(game, village, group.ToList());
            else
            {
                foreach (Resident levy in group.Where(l => l is { SquadId: 0, IsWounded: false })) SquadBehavior.JoinLevy(game, levy);
            }
        }
    }

    /// <summary>Sends a squad home early.</summary>
    public static void Dismiss(GameState game, Squad squad) => SendHome(game, game.FindNeighbor(squad.VassalId)!, SquadBehavior.MembersOf(game, squad).ToList());

    /// <summary>Anyone standing guard in their own village does not fight against their people in a revolt.</summary>
    public static void Desert(GameState game, Neighbor village)
    {
        foreach (Resident levy in LeviesOf(game, village).Where(l => game.FindCampaign(l.CampaignId) is { State: CampaignState.Camping } c && c.NeighborId == village.Id).ToList())
        {
            CampaignBehavior.Leave(levy);
            Return(game, village, levy);
        }
    }

    /// <summary>One of them fell in service or stays in captivity forever.</summary>
    public static void Lose(GameState game, Resident levy)
    {
        if (game.FindNeighbor(levy.LevyOf) is not { } village) return;
        village.Vassalage?.ChangeLoyalty(FallenLoyalty);
        village.Alliance?.ChangeTrust(FallenTrust);
        village.ChangeRelation(FallenRelation);
        game.AddNews(new LevyFallen(levy.Name, village.Name));
    }

    private static bool IsFree(Resident levy) => levy is { CampaignId: 0, CaravanId: 0 };

    private static void SendHome(GameState game, Neighbor village, List<Resident> levies)
    {
        foreach (Resident levy in levies)
        {
            Return(game, village, levy);
            var stranger = new Stranger { Person = levy, FailedOffers = Stranger.MaxFailedOffers };
            game.AddStranger(stranger);
            StrangerBehavior.Leave(game, stranger);
        }
        if (levies.Count > 0) game.AddNews(new LevyWentHome(village.Name, levies.Count));
    }

    /// <summary>At home they count again immediately, and their weapon goes into the supplies.</summary>
    private static void Return(GameState game, Neighbor village, Resident levy)
    {
        if (levy.Weapon != Weapon.None) village.Stock[levy.Weapon == Weapon.Sword ? Resource.Swords : Resource.Bows]++;
        if (levy.Carrying is { } goods) game.Stock.Add(goods);
        levy.Carrying = null;
        Discharge(game, levy);
        game.RemoveResident(levy);
        village.Residents = Math.Min(village.Residents + 1, village.HouseCount * Neighbor.ResidentsPerHouse);
    }

    /// <summary>Their village no longer exists, so they stay with us as residents.</summary>
    private static void Settle(GameState game, Neighbor village, List<Resident> levies)
    {
        foreach (Resident levy in levies)
        {
            if (levy.Weapon != Weapon.None) game.Stock[levy.Weapon == Weapon.Sword ? Resource.Swords : Resource.Bows]++;
            Discharge(game, levy);
        }
        game.CountVillagers();
        game.AddNews(new LevyStayed(village.Name, levies.Count));
    }

    private static void Discharge(GameState game, Resident levy)
    {
        Squad? squad = game.FindSquad(levy.SquadId);
        levy.LevyOf = 0;
        levy.EmployerId = null;
        SquadBehavior.Remove(levy);
        if (squad is not null && !SquadBehavior.MembersOf(game, squad).Any()) game.RemoveSquad(squad);
    }
}
