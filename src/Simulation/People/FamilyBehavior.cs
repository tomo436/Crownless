using Crownless.Simulation.Combat;
using Crownless.Simulation.Economy;
using Crownless.Simulation.Realms;
using Crownless.Simulation.Time;

namespace Crownless.Simulation.People;

/// <summary>Why the leader cannot marry someone right now.</summary>
public enum MarriageProblem
{
    None,
    NoLeader,
    /// <summary>One of them is still a child.</summary>
    TooYoung,
    /// <summary>One of them already has a wife or husband.</summary>
    Married,
    Related,
    /// <summary>Only happy people marry the leader.</summary>
    Unwilling,
    /// <summary>One of them is away or in a squad.</summary>
    Away,
    /// <summary>There is not enough food for the feast.</summary>
    NoFeast,
}

/// <summary>Growing up, weddings, births, old age and the succession. All numbers are starting values open to balancing.</summary>
internal static class FamilyBehavior
{
    /// <summary>Meals eaten at the leader's wedding.</summary>
    public const int FeastMeals = 10;

    private const int TicksPerLifeYear = GameDate.TicksPerYear / Resident.LifeYearsPerYear;

    // Weddings
    private const int WeddingPercentPerDay = 8;
    private const int MaxAgeDifference = 15;
    private const int MaxWeddingAge = 45;
    private const float MinContentment = 40f;
    private const float FeastContentment = 10f;

    // Births
    private const int MaxMotherAge = 42;
    private const int MaxChildren = 3;
    private const int BirthsPerThousandDays = 25;
    private const int MinDaysOfFood = 15;

    // Old age. From here on dying within a year becomes more likely with every year of age.
    private const int FrailFrom = 58;
    private const int DeathPercentPerYearOfAge = 3;

    // The next generation takes after its parents.
    private const int MinSkill = 1;
    private const int MaxSkill = 10;
    private const int SkillSpread = 2;
    private const int InheritTraitPercent = 50;

    // Losing someone from the family weighs heavier than losing a neighbour.
    private const float FamilyGrief = 25f;

    /// <summary>Vassals swore loyalty to the family, not to a stranger.</summary>
    private const float OutsiderLoyalty = -15f;

    public static bool IsAdult(Resident resident, GameDate date) => resident.AgeAt(date) >= Resident.AdultAge;

    public static Resident? FindSpouse(GameState game, Resident resident) => resident.SpouseId == 0 ? null : game.Residents.FirstOrDefault(r => r.Id == resident.SpouseId);

    public static IEnumerable<Resident> ChildrenOf(GameState game, Resident parent) => game.Residents.Where(r => r.MotherId == parent.Id || r.FatherId == parent.Id);

    /// <summary>Whoever follows if the player has appointed nobody: the eldest grown child, then other descendants of the family, then the wife or husband.</summary>
    public static Resident? FindHeir(GameState game, Resident leader) =>
        game.Residents.Where(r => r is { IsOfRulingFamily: true, IsChild: false, IsLeader: false } && r != leader)
            .OrderBy(r => !IsParent(leader, r)).ThenBy(r => r.BornTick).ThenBy(r => r.Id).FirstOrDefault() ?? FindSpouse(game, leader);

    /// <summary>Whether this successor continues the family of the leader.</summary>
    public static bool ContinuesFamily(Resident leader, Resident next) => next.IsOfRulingFamily || leader.SpouseId == next.Id;

    /// <summary>Spouses, parents, children and siblings.</summary>
    private static bool IsFamily(Resident a, Resident b) => a.SpouseId == b.Id || IsParent(a, b) || IsParent(b, a) || AreSiblings(a, b);

    public static MarriageProblem CheckMarriage(GameState game, Resident partner)
    {
        if (game.Leader is not { } leader || partner == leader) return MarriageProblem.NoLeader;
        if (partner.IsChild || leader.IsChild) return MarriageProblem.TooYoung;
        if (partner.SpouseId != 0 || leader.SpouseId != 0) return MarriageProblem.Married;
        if (IsParent(leader, partner) || IsParent(partner, leader) || AreSiblings(leader, partner)) return MarriageProblem.Related;
        if (partner.IsLevy || IsAway(partner) || IsAway(leader) || partner.SquadId != 0) return MarriageProblem.Away;
        if (partner.Contentment < GameState.WillingContentment) return MarriageProblem.Unwilling;
        return game.Stock.Food < FeastMeals ? MarriageProblem.NoFeast : MarriageProblem.None;
    }

    /// <summary>The whole village celebrates the leader's wedding.</summary>
    public static bool TryMarry(GameState game, Resident partner)
    {
        if (CheckMarriage(game, partner) != MarriageProblem.None) return false;
        for (int i = 0; i < FeastMeals; i++) game.Stock.TryTakeMeal();
        Marry(game, game.Leader!, partner);
        foreach (Resident guest in game.Residents) guest.Contentment = Needs.Clamp(guest.Contentment + FeastContentment);
        return true;
    }

    public static void StartDay(GameState game)
    {
        EndMarriages(game);
        foreach (Resident child in game.Residents.Where(r => r.IsChild && IsAdult(r, game.Date)).ToList())
        {
            child.IsChild = false;
            game.AddNews(new ChildGrewUp(child.Name, child.IsFemale));
        }
        foreach (Resident resident in game.Residents.Where(r => !r.IsLevy && !IsAway(r))) Age(game, resident);
        ArrangeWedding(game);
        foreach (Resident mother in game.Residents.Where(r => CanBecomeMother(game, r)).ToList())
        {
            if (!HasRoomForChild(game)) break;
            if (game.Fate.Next(1000) < BirthsPerThousandDays) GiveBirth(game, mother, FindSpouse(game, mother)!);
        }
    }

    /// <summary>Whoever is gone for good leaves nobody behind who is still married. Captives may come back.</summary>
    private static void EndMarriages(GameState game)
    {
        HashSet<int> known = game.People.Select(p => p.Id).ToHashSet();
        foreach (Resident resident in game.Residents.Where(r => r.SpouseId != 0 && !known.Contains(r.SpouseId))) resident.SpouseId = 0;
    }

    /// <summary>Family members mourn in addition to the rest of the village.</summary>
    public static void Mourn(GameState game, IReadOnlyCollection<Resident> dead)
    {
        foreach (Resident resident in game.Residents)
        {
            int lost = dead.Count(d => IsFamily(resident, d));
            if (lost > 0) resident.Contentment = Needs.Clamp(resident.Contentment - FamilyGrief * lost);
        }
    }

    /// <summary>Remembers the new leader. A stranger on the throne costs the loyalty of the vassals.</summary>
    public static void Crown(GameState game, Resident old, Resident next)
    {
        bool isFamily = ContinuesFamily(old, next);
        game.Chronicle.Add(new Reign(next.Name, next.IsFemale, game.Date.Tick, isFamily));
        next.IsOfRulingFamily = true;
        game.AddNews(new LeaderSucceeded(next.Name, isFamily));
        if (isFamily) return;
        // A new family begins.
        foreach (Resident resident in game.Residents) resident.IsOfRulingFamily = resident == next || IsParent(next, resident);
        foreach (Neighbors.Neighbor vassal in game.Vassals) vassal.Vassalage!.ChangeLoyalty(OutsiderLoyalty);
    }

    public static Resident GiveBirth(GameState game, Resident mother, Resident father)
    {
        GameRandom random = game.Fate;
        bool isFemale = random.Next(2) == 0;
        var child = new Resident
        {
            Id = game.NextResidentId++,
            Name = ResidentNames.Pick(random, isFemale, game.People.Select(p => p.Name)),
            IsFemale = isFemale,
            IsChild = true,
            Look = random.Next(StartingVillage.VillagerLooks),
            BornTick = game.Date.Tick,
            MotherId = mother.Id,
            FatherId = father.Id,
            IsOfRulingFamily = mother.IsOfRulingFamily || father.IsOfRulingFamily,
            Charisma = Inherit(random, mother.Charisma, father.Charisma),
            Leadership = Inherit(random, mother.Leadership, father.Leadership),
            Administration = Inherit(random, mother.Administration, father.Administration),
            Traits = [InheritTrait(random, mother, father)],
            Tile = mother.Tile,
        };
        game.AddResident(child);
        game.Chronicle.Births++;
        game.AddNews(new ChildBorn(child.Name, isFemale, mother.Name, father.Name));
        return child;
    }

    /// <summary>How likely someone of this age dies of old age within a game year, in percent.</summary>
    public static int GetDeathPercentPerYear(int age) => Math.Clamp((age - FrailFrom) * DeathPercentPerYearOfAge, 0, 100);

    private static void Age(GameState game, Resident resident)
    {
        int percent = GetDeathPercentPerYear(resident.AgeAt(game.Date));
        if (percent == 0 || game.Fate.Next(100 * GameDate.DaysPerYear) >= percent) return;
        resident.Health = 0;
        resident.KilledBy = DeathCause.OldAge;
    }

    /// <summary>At most one couple a day, so that the village has something to celebrate for longer.</summary>
    private static void ArrangeWedding(GameState game)
    {
        List<Resident> singles = game.Residents.Where(r => IsLooking(game, r)).ToList();
        foreach (Resident bride in singles.Where(r => r.IsFemale))
        {
            if (game.Fate.Next(100) >= WeddingPercentPerDay) continue;
            Resident? groom = singles
                .Where(r => !r.IsFemale && !AreSiblings(r, bride) && !IsParent(r, bride) && !IsParent(bride, r) && AgeDifference(r, bride) <= MaxAgeDifference)
                .OrderBy(r => AgeDifference(r, bride)).ThenBy(r => r.Id).FirstOrDefault();
            if (groom is null) continue;
            Marry(game, bride, groom);
            return;
        }
    }

    private static void Marry(GameState game, Resident one, Resident other)
    {
        one.SpouseId = other.Id;
        other.SpouseId = one.Id;
        game.AddNews(new CoupleMarried(one.Name, other.Name, one.IsLeader || other.IsLeader));
    }

    /// <summary>The leader's marriage is up to the player.</summary>
    private static bool IsLooking(GameState game, Resident resident) =>
        resident is { IsLeader: false, IsChild: false, SpouseId: 0, IsLevy: false } && !IsAway(resident)
        && resident.Contentment >= MinContentment && resident.AgeAt(game.Date) <= MaxWeddingAge;

    private static bool CanBecomeMother(GameState game, Resident resident) =>
        resident is { IsFemale: true, IsChild: false, IsFit: true, SpouseId: not 0 } && !IsAway(resident)
        && resident.AgeAt(game.Date) <= MaxMotherAge && resident.Contentment >= MinContentment
        && FindSpouse(game, resident) is { IsFemale: false } father && !IsAway(father)
        && ChildrenOf(game, resident).Count(c => c.IsChild) < MaxChildren;

    /// <summary>A free bed and full storage. That way the player decides whether the village grows.</summary>
    private static bool HasRoomForChild(GameState game) => game.Villagers < game.Housing && Provisions.DaysOfFood(game) >= MinDaysOfFood;

    private static bool IsAway(Resident resident) => resident.CaravanId != 0 || resident.CampaignId != 0;

    private static bool IsParent(Resident parent, Resident child) => child.MotherId == parent.Id || child.FatherId == parent.Id;

    private static bool AreSiblings(Resident a, Resident b) => (a.MotherId != 0 && a.MotherId == b.MotherId) || (a.FatherId != 0 && a.FatherId == b.FatherId);

    private static int AgeDifference(Resident a, Resident b) => (int)(Math.Abs(a.BornTick - b.BornTick) / TicksPerLifeYear);

    private static int Inherit(GameRandom random, int mother, int father) =>
        Math.Clamp((mother + father + random.Next(2)) / 2 + random.Next(-SkillSpread, SkillSpread + 1), MinSkill, MaxSkill);

    private static Trait InheritTrait(GameRandom random, Resident mother, Resident father)
    {
        Trait[] known = [.. mother.Traits, .. father.Traits];
        return known.Length > 0 && random.Next(100) < InheritTraitPercent ? known[random.Next(known.Length)] : (Trait)random.Next(Enum.GetValues<Trait>().Length);
    }
}
