using Crownless.Simulation.Economy;
using Crownless.Simulation.Neighbors;
using Crownless.Simulation.People;
using Crownless.Simulation.Recruiting;
using Crownless.Simulation.Time;
using Crownless.Simulation.World;

namespace Crownless.Simulation.Combat;

/// <summary>Captives of both sides: holding, feeding, releasing, ransoming and persuading them.</summary>
internal static class CaptiveBehavior
{
    private const float HungryBelow = 40f;
    private const int RestTicks = 100;
    private const int StaysWithin = 4;

    private const float ReleaseReputation = 1f;
    private const float ReleaseRelation = 4f;

    // Ransom in gold
    public const int PriceOfOurs = 20;
    private const int MaxRansom = 25;
    private const int MinRansom = 5;
    private const int RansomDivisor = 2;

    // Persuasion, in percent
    private const int BaseChance = 10;
    private const int ChancePerCharisma = 3;
    private const float ChancePerReputation = 0.5f;
    private const int NoHomeBonus = 15;
    private const int RefusalMalus = 15;
    private const int MinChance = 5;
    private const int MaxChance = 80;
    private const float WelcomeContentment = 50f;

    /// <summary>The campaign takes a wounded defender along. Without a campaign it is an attacker already lying in our village.</summary>
    public static void Take(GameState game, Campaign? campaign, Neighbor home, Defender defender)
    {
        Resident person = StartingVillage.CreatePerson(game, defender.Tile);
        person.Health = defender.Health;
        person.IsWounded = true;
        game.AddCaptive(new Captive { Person = person, NeighborId = home.Id, CampaignId = campaign?.Id ?? 0, EndTick = campaign is null ? GetEnd(game) : 0 });
    }

    /// <summary>One of ours is left wounded in the foreign village. The village keeps the weapon.</summary>
    public static void Lose(GameState game, Neighbor village, Resident member)
    {
        if (member.Soldier != SoldierKind.None) village.Stock[Barracks.WeaponOf(member.Soldier)]++;
        else if (member.IsLevy && member.Weapon != Weapon.None) village.Stock[member.Weapon == Weapon.Sword ? Resource.Swords : Resource.Bows]++;
        member.Soldier = SoldierKind.None;
        member.Training = 0;
        member.IsPaid = false;
        member.Weapon = Weapon.None;
        member.EmployerId = null;
        CampaignBehavior.Leave(member);
        ResidentBehavior.Release(member);
        game.RemoveResident(member);
        game.AddCaptive(new Captive { Person = member, IsOurs = true, NeighborId = village.Id, EndTick = GetEnd(game) });
    }

    public static void Update(GameState game)
    {
        foreach (Captive captive in game.Captives.ToArray())
        {
            Neighbor village = game.FindNeighbor(captive.NeighborId)!;
            Campaign? campaign = game.FindCampaign(captive.CampaignId);
            Resident person = captive.Person;
            Needs.Advance(person, new Surroundings(game.Date, game.Climate, game.IsStorm), isNearFire: true, hasHome: true);
            if (person.IsWounded && person.Health >= Fighting.RecoveredAbove) person.IsWounded = false;
            if (person.Satiety < HungryBelow && TryFeed(game, captive, village, campaign)) person.Satiety = Needs.Clamp(person.Satiety + Needs.MealValue);

            if (captive.IsOurs)
            {
                if (village.IsAbandoned) BringHome(game, village, captive);
                else if (game.Date.Tick >= captive.EndTick) Settle(game, village, captive);
                else Move(game, captive, village.Square);
            }
            // Without food or a guard the captive runs away.
            else if (person.Satiety <= 0 || (captive.CampaignId != 0 && campaign is null))
            {
                game.AddNews(new CaptiveEscaped(person.Name, village.Name));
                GoHome(game, village, captive);
            }
            else if (campaign is not null) Follow(game, campaign, person);
            else if (game.Date.Tick >= captive.EndTick)
            {
                game.AddNews(new CaptiveWentHome(person.Name, village.Name));
                GoHome(game, village, captive);
            }
            else Move(game, captive, game.Map.Structures.Where(s => s.Kind == StructureKind.Campfire).SelectMany(s => s.AccessTiles));
        }
    }

    /// <summary>The campaign is home. The time limit starts now.</summary>
    public static void Arrive(GameState game, Campaign campaign)
    {
        foreach (Captive captive in game.Captives.Where(c => c.CampaignId == campaign.Id))
        {
            captive.CampaignId = 0;
            captive.EndTick = GetEnd(game);
            Movement.KeepOnlyCurrentStep(captive.Person);
            captive.Person.WaitTicks = 0;
        }
    }

    /// <summary>After a victory all our people held in this village go free.</summary>
    public static void FreeOurs(GameState game, Neighbor village, Campaign campaign)
    {
        List<Captive> ours = game.Captives.Where(c => c.IsOurs && c.NeighborId == village.Id).ToList();
        foreach (Captive captive in ours) Rejoin(game, captive, campaign);
        if (ours.Count > 0) game.AddNews(new CaptivesFreed(village.Name, ours.Count));
    }

    /// <summary>When a village becomes your vassal, everyone on both sides goes free.</summary>
    public static void MakePeace(GameState game, Neighbor village)
    {
        List<Captive> captives = game.Captives.Where(c => c.NeighborId == village.Id).ToList();
        foreach (Captive captive in captives)
        {
            if (captive.IsOurs) BringHome(game, village, captive);
            else GoHome(game, village, captive);
        }
        int ours = captives.Count(c => c.IsOurs);
        if (ours > 0) game.AddNews(new CaptivesFreed(village.Name, ours));
    }

    public static bool TryRelease(GameState game, Captive captive)
    {
        if (!IsHeldHere(game, captive)) return false;
        Neighbor home = game.FindNeighbor(captive.NeighborId)!;
        game.ChangeReputation(ReleaseReputation);
        home.ChangeRelation(ReleaseRelation);
        GoHome(game, home, captive);
        return true;
    }

    /// <summary>Ransom for the captive, or 0 if their village cannot pay. For our own people it is what we pay.</summary>
    public static int GetRansom(GameState game, Captive captive)
    {
        if (captive.IsOurs) return PriceOfOurs;
        Neighbor home = game.FindNeighbor(captive.NeighborId)!;
        int price = Math.Min(MaxRansom, home.Stock[Resource.Gold] / RansomDivisor);
        return home.IsAbandoned || price < MinRansom ? 0 : price;
    }

    public static bool TryRansom(GameState game, Captive captive)
    {
        if (!game.Captives.Contains(captive)) return false;
        Neighbor village = game.FindNeighbor(captive.NeighborId)!;
        var price = new Goods(Resource.Gold, GetRansom(game, captive));
        if (captive.IsOurs)
        {
            if (!game.Stock.TryTake(price)) return false;
            village.Stock.Add(price);
            BringHome(game, village, captive);
            return true;
        }
        if (price.Amount == 0 || !IsHeldHere(game, captive) || !village.Stock.TryTake(price)) return false;
        game.Stock.Add(price);
        GoHome(game, village, captive);
        return true;
    }

    /// <summary>Harder than with wanderers, because the captive fought against us.</summary>
    /// <returns>Chance of success in percent, 0 if the captive no longer talks about it.</returns>
    public static int GetChance(GameState game, Captive captive)
    {
        if (!IsHeldHere(game, captive) || captive.Refusals >= Captive.MaxRefusals || game.Leader is not { } leader) return 0;
        Neighbor home = game.FindNeighbor(captive.NeighborId)!;
        int chance = BaseChance + ChancePerCharisma * leader.Charisma
            + (int)((game.Reputation - GameState.StartingReputation) * ChancePerReputation)
            + (home.IsAbandoned || home.IsHungry ? NoHomeBonus : 0) - RefusalMalus * captive.Refusals;
        return Math.Clamp(chance, MinChance, MaxChance);
    }

    public static bool TryPersuade(GameState game, Captive captive)
    {
        int chance = GetChance(game, captive);
        if (chance == 0) return false;
        if (game.Random.Next(100) >= chance)
        {
            captive.Refusals++;
            return false;
        }
        game.RemoveCaptive(captive);
        captive.Person.Contentment = WelcomeContentment;
        ResidentBehavior.Release(captive.Person);
        game.AddResident(captive.Person);
        game.Chronicle.Recruited++;
        return true;
    }

    private static long GetEnd(GameState game) => game.Date.Tick + Captive.MaxDays * GameDate.TicksPerDay;

    /// <summary>Whether the captive is in our village and can be talked to.</summary>
    private static bool IsHeldHere(GameState game, Captive captive) => captive is { IsOurs: false, CampaignId: 0 } && game.Captives.Contains(captive);

    private static bool TryFeed(GameState game, Captive captive, Neighbor village, Campaign? campaign)
    {
        if (!captive.IsOurs) return campaign is null ? game.Stock.TryTakeMeal() : CampaignBehavior.TryTakeMeal(campaign);
        // Even a starving village spares something for them.
        village.Stock.TryTakeMeal();
        return true;
    }

    private static void Follow(GameState game, Campaign campaign, Resident person)
    {
        if (Walk(game, person)) return;
        if (campaign.State == CampaignState.Returning && !CampaignBehavior.HasArrived(campaign, person)) CampaignBehavior.GoOn(game, campaign, person);
    }

    /// <summary>Stays near these tiles.</summary>
    private static void Move(GameState game, Captive captive, IEnumerable<TilePos> places)
    {
        Resident person = captive.Person;
        if (Walk(game, person)) return;
        List<TilePos> all = places.Where(game.Map.IsWalkable).ToList();
        person.WaitTicks = RestTicks;
        if (all.Count == 0 || all.Exists(p => Fighting.Distance(p, person.Tile) <= StaysWithin) || game.Pathfinder.IsBusy) return;
        HashSet<TilePos> taken = game.Captives.Where(c => c != captive).Select(c => c.Person.Destination).ToHashSet();
        List<TilePos> free = all.Where(p => !taken.Contains(p)).ToList();
        Movement.TryStart(game, person, free.Count > 0 ? free : all);
    }

    /// <returns>True while still walking or waiting.</returns>
    private static bool Walk(GameState game, Resident person)
    {
        if (person.NextTile is not null)
        {
            if (Movement.Advance(person) && person.NextTile is not null) Movement.BeginStep(game.Map, person);
            return true;
        }
        if (person.WaitTicks == 0) return false;
        person.WaitTicks--;
        return true;
    }

    /// <summary>Leaves the area. At home they count again immediately.</summary>
    private static void GoHome(GameState game, Neighbor home, Captive captive)
    {
        game.RemoveCaptive(captive);
        if (!home.IsAbandoned) home.Residents = Math.Min(home.Residents + 1, home.HouseCount * Neighbor.ResidentsPerHouse);
        var stranger = new Stranger { Person = captive.Person, FailedOffers = Stranger.MaxFailedOffers };
        game.AddStranger(stranger);
        StrangerBehavior.Leave(game, stranger);
    }

    /// <summary>If nobody pays the ransom, they stay there forever.</summary>
    private static void Settle(GameState game, Neighbor village, Captive captive)
    {
        game.RemoveCaptive(captive);
        village.Residents = Math.Min(village.Residents + 1, village.HouseCount * Neighbor.ResidentsPerHouse);
        game.AddNews(new CaptiveStayed(captive.Person.Name, village.Name));
        if (captive.Person.IsLevy) Realms.LevyBehavior.Lose(game, captive.Person);
    }

    private static void BringHome(GameState game, Neighbor village, Captive captive)
    {
        if (CampaignBehavior.StartJourneyHome(game, village) is { } journey) Rejoin(game, captive, journey);
        else
        {
            game.RemoveCaptive(captive);
            game.AddResident(captive.Person);
        }
    }

    private static void Rejoin(GameState game, Captive captive, Campaign campaign)
    {
        game.RemoveCaptive(captive);
        ResidentBehavior.Release(captive.Person);
        captive.Person.CampaignId = campaign.Id;
        captive.Person.IsTravelling = true;
        captive.Person.Activity = Activity.Marching;
        game.AddResident(captive.Person);
    }
}
