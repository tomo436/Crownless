using System;
using System.Collections.Generic;
using System.Linq;
using Crownless.Simulation;
using Crownless.Simulation.Combat;
using Crownless.Simulation.Economy;
using Crownless.Simulation.Neighbors;
using Crownless.Simulation.People;
using Crownless.Simulation.Realms;
using Crownless.Simulation.Recruiting;
using Crownless.Simulation.Time;
using Crownless.Simulation.Trade;
using Crownless.Simulation.Victory;
using Crownless.Simulation.World;

namespace Crownless;

/// <summary>Names and descriptions for everything from the simulation.</summary>
public static class Texts
{
    /// <summary>Below this another hunter's lodge is not worthwhile.</summary>
    private const float ScarceWildlife = 0.5f;

    private const int FewTrees = 60;

    public static string Name(Season season) => season switch
    {
        Season.Spring => L.T("Spring"),
        Season.Summer => L.T("Summer"),
        Season.Autumn => L.T("Autumn"),
        Season.Winter => L.T("Winter"),
        _ => throw new ArgumentOutOfRangeException(nameof(season)),
    };

    public static string Name(Biome biome) => biome switch
    {
        Biome.Grassland => L.T("Grassland"),
        Biome.Mountains => L.T("Mountains"),
        Biome.Snow => L.T("Snow"),
        Biome.Desert => L.T("Desert"),
        _ => throw new ArgumentOutOfRangeException(nameof(biome)),
    };

    public static string Name(Resource resource) => resource switch
    {
        Resource.Wood => L.T("Wood"),
        Resource.Coal => L.T("Coal"),
        Resource.Grain => L.T("Grain"),
        Resource.Bread => L.T("Bread"),
        Resource.Meat => L.T("Meat"),
        Resource.Stone => L.T("Stone"),
        Resource.Iron => L.T("Iron"),
        Resource.Tools => L.T("Tools"),
        Resource.Swords => L.T("Swords"),
        Resource.Bows => L.T("Bows"),
        Resource.Gold => L.T("Gold"),
        Resource.Salt => L.T("Salt"),
        Resource.Clothes => L.T("Clothing"),
        Resource.Wool => L.T("Wool"),
        _ => throw new ArgumentOutOfRangeException(nameof(resource)),
    };

    /// <summary>Anyone with vassals lives in a royal hall.</summary>
    public static string Name(GameState game, StructureKind kind) => kind == StructureKind.LeaderHouse && game.Vassals.Any() ? L.T("Royal Hall") : Name(kind);

    public static string Name(StructureKind kind) => kind switch
    {
        StructureKind.Campfire => L.T("Campfire"),
        StructureKind.Hut => L.T("Hut"),
        StructureKind.LeaderHouse => L.T("Leader's House"),
        StructureKind.Storage => L.T("Storage"),
        StructureKind.Farmhouse => L.T("Farm"),
        StructureKind.HunterLodge => L.T("Hunter's Lodge"),
        StructureKind.Workshop => L.T("Builder's Hut"),
        StructureKind.CharcoalKiln => L.T("Charcoal Kiln"),
        StructureKind.Bakery => L.T("Bakery"),
        StructureKind.Woodcutter => L.T("Woodcutter"),
        StructureKind.Quarry => L.T("Quarry"),
        StructureKind.Mine => L.T("Mine"),
        StructureKind.Smithy => L.T("Smithy"),
        StructureKind.Barracks => L.T("Barracks"),
        StructureKind.TradingPost => L.T("Trading Post"),
        StructureKind.Well => L.T("Well"),
        StructureKind.Healer => L.T("Healer"),
        StructureKind.Townhouse => L.T("Townhouse"),
        StructureKind.Pasture => L.T("Pasture"),
        StructureKind.Weaver => L.T("Weaver"),
        StructureKind.Chapel => L.T("Chapel"),
        StructureKind.Watchtower => L.T("Watchtower"),
        StructureKind.Wall => L.T("Wall"),
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    public static string Description(StructureKind kind) => kind switch
    {
        StructureKind.Campfire => L.T("Everyone warms up here.\nIt burns coal in winter."),
        StructureKind.Hut => L.T("Housing for 4 people."),
        StructureKind.LeaderHouse => L.T("Housing for 2 people."),
        StructureKind.Storage => L.T("All supplies are kept here,\nand this is where people eat."),
        StructureKind.Farmhouse => L.T("Sows grain in spring and\nharvests it in autumn."),
        StructureKind.HunterLodge => L.T("Provides meat all year,\na little less in winter.\nGame grows back slowly."),
        StructureKind.Workshop => L.T("Builders work twice\nas fast as others."),
        StructureKind.CharcoalKiln => L.T("Turns 2 wood into 4 coal."),
        StructureKind.Bakery => L.T("Turns 4 grain into 8 bread."),
        StructureKind.Woodcutter => L.T("Fells trees. The closer\nthe forest, the faster."),
        StructureKind.Quarry => L.T("Breaks stone. Has to stand\nnear grey rocks."),
        StructureKind.Mine => L.T("Mines iron or gold. Has to stand\nnear iron or gold ore."),
        StructureKind.Smithy => L.T("Tools make residents work\nfaster. Swords and bows are\nneeded for soldiers."),
        StructureKind.Barracks => L.T("Trains up to 4 soldiers.\nThey always stand ready but do\nnot work, and cost pay or\ntwice the food."),
        StructureKind.TradingPost => L.T("Sends caravans with goods to\nthe neighbouring villages. The\ncarriers are missing at work\nuntil they return."),
        StructureKind.Well => L.T("Waters fields nearby in a\ndrought and makes it twice\nas easy to put out fires."),
        StructureKind.Healer => L.T("Cares for the sick and the\nwounded, so that they recover\nfaster and rarely die."),
        StructureKind.Townhouse => L.T("Housing for 8 people.\nStone walls do not burn."),
        StructureKind.Pasture => L.T("Sheep graze around it and are\nshorn from spring to autumn."),
        StructureKind.Weaver => L.T("Turns 2 wool into 1 piece of\nclothing, for the winter or\nfor sale."),
        StructureKind.Chapel => L.F($"Makes up to {GameState.SeatsPerChapel} residents\nmore content."),
        StructureKind.Watchtower => L.F($"Shoots at attackers up to {GameState.WatchtowerRange} tiles\naway while residents are near."),
        StructureKind.Wall => L.T("Forces attackers to take a detour.\nA gate always has to stay open."),
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    public static string Name(SoldierKind kind, bool isFemale) => kind switch
    {
        SoldierKind.Swordsman => isFemale ? L.T("Swordswoman") : L.T("Swordsman"),
        SoldierKind.Archer => isFemale ? L.T("Archer", "female") : L.T("Archer"),
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    /// <summary>A soldier's profession, for recruits with progress.</summary>
    public static string DescribeSoldier(Resident soldier) => Name(soldier.Soldier, soldier.IsFemale)
        + (soldier.IsTrainedSoldier ? soldier.IsWounded ? L.T(", wounded") : "" : L.F($", still training ({soldier.TrainingProgress:P0})"));

    /// <summary>Why the barracks train nobody.</summary>
    public static string Describe(RecruitProblem problem, SoldierKind kind) => problem switch
    {
        RecruitProblem.None => "",
        RecruitProblem.NotBuilt => L.T("The barracks are not finished yet."),
        RecruitProblem.Full => L.T("All places are taken."),
        RecruitProblem.NoWeapon => kind == SoldierKind.Archer ? L.T("There is no bow in storage.") : L.T("There is no sword in storage."),
        RecruitProblem.NoOne => L.T("Nobody is healthy and free."),
        _ => throw new ArgumentOutOfRangeException(nameof(problem)),
    };

    public static string Name(Squad squad) => squad.IsLevy ? L.F($"Levy {squad.Id}") : NameSquad(squad.Id, squad.IsProfessional);

    public static string People(int count) => count == 1 ? L.T("one person") : L.F($"{count} people");

    private static string NameSquad(int id, bool isProfessional) => isProfessional ? L.F($"Soldiers {id}") : L.F($"Squad {id}");

    public static string Name(AnimalKind kind) => kind switch
    {
        AnimalKind.Wolf => L.T("Wolf"),
        AnimalKind.Bear => L.T("Bear"),
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    public static string Name(Enemy enemy) => enemy switch { Animal animal => Name(animal.Kind), Defender defender => Name(defender), _ => L.T("Bandit") };

    private static string Name(Defender defender) => (defender.IsInvader, defender.IsFemale && defender.Weapon == Weapon.None) switch
    {
        (true, false) => L.T("Attacker"),
        (true, true) => L.T("Attacker", "female"),
        (false, false) => L.T("Defender"),
        (false, true) => L.T("Defender", "female"),
    };

    public static string Description(Enemy enemy) => enemy is Animal animal ? Description(animal.Kind)
        : enemy is Defender { IsInvader: true } ? L.T("Belongs to an army that wants to\nplunder your storage.")
        : enemy is Defender ? L.T("Fights for their village.")
        : L.T("Wants loot, not blood. Only strikes when\nsomeone resists or enters the camp.");

    public static string DescribeState(Enemy enemy) => enemy switch
    {
        Bandit { Carrying: { } goods } => L.F($"Carrying off loot: {goods.Amount} {Name(goods.Resource)}"),
        Defender { State: DefenderState.Down } => L.T("Lies wounded on the ground"),
        Defender { State: DefenderState.Fleeing } => L.T("Running home"),
        Defender { IsInvader: true, IsLeaving: true } => L.T("Leaving"),
        Defender { IsInvader: true, TargetId: 0 } => L.T("Marching against your village"),
        Defender { TargetId: 0 } => L.T("Awaiting the attack"),
        { IsLeaving: true } => enemy is Bandit ? L.T("Fleeing") : L.T("Leaving"),
        Bandit { State: BanditState.Returning } => L.T("Leaving"),
        Bandit { State: BanditState.Ambushing, TargetId: 0 } => L.T("Ambushing your caravan!"),
        Bandit { State: BanditState.Raiding, TargetId: 0 } => L.T("Wants to plunder your storage!"),
        { IsHunting: true } => L.T("Attacking!"),
        _ => enemy is Bandit ? L.T("Guarding the bandit camp") : L.T("Roaming around"),
    };

    public static string LetLeaderAttack(GameState game) => game.Leader is { IsFemale: true } ? L.T("Let leader attack", "female") : L.T("Let leader attack");

    /// <summary>Goods in one line, from four kinds on in several.</summary>
    public static string List(IReadOnlyList<Goods> goods) => goods.Count == 0 ? L.T("nothing")
        : string.Join(",\n", goods.Select(g => $"{g.Amount} {Name(g.Resource)}").Chunk(3).Select(line => string.Join(", ", line)));

    public static string Title(Ruler ruler) => Title(ruler.Name, ruler.IsFemale);

    public static string Title(string name, bool isFemale) => isFemale ? L.F($"Queen {name}") : L.F($"King {name}");

    /// <summary>Who rules a foreign kingdom, how old and how demanding.</summary>
    public static string Describe(Ruler ruler, GameDate date, bool isGreedy) =>
        L.F($"Ruled by {Title(ruler)}, aged {ruler.GetAge(date)}") + (isGreedy ? L.T(", greedy") : "")
        + (ruler.Heir is { } heir ? L.F($"\nHeir: {heir.Name}, aged {heir.GetAge(date)}") : L.T("\nHas no heir"));

    public static string InDays(int days) => days == 1 ? L.T("1 day") : L.F($"{days} days", "dative");

    public static string Description(AnimalKind kind) => kind switch
    {
        AnimalKind.Wolf => L.T("Hunts in a pack those who stray from the fire."),
        AnimalKind.Bear => L.T("Only attacks those who come too close.\nIt can hardly be defeated alone."),
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    public static string Name(WorkPriority priority) => priority switch
    {
        WorkPriority.Off => L.T("Off"),
        WorkPriority.Low => L.T("Low"),
        WorkPriority.Normal => L.T("Normal"),
        WorkPriority.High => L.T("High"),
        _ => throw new ArgumentOutOfRangeException(nameof(priority)),
    };

    public static string Name(Trait trait) => trait switch
    {
        Trait.Diligent => L.T("diligent"),
        Trait.Brave => L.T("brave"),
        Trait.Greedy => L.T("greedy"),
        Trait.Sickly => L.T("sickly"),
        _ => throw new ArgumentOutOfRangeException(nameof(trait)),
    };

    public static string Describe(PlacementResult result) => result switch
    {
        PlacementResult.Ok => L.T("Click to build, Esc to cancel"),
        PlacementResult.Blocked => L.T("There is no free space here"),
        PlacementResult.Infertile => L.T("No grain grows in the mountains"),
        PlacementResult.Unreachable => L.T("That would block a path"),
        PlacementResult.NotEnoughWood => L.T("Not enough wood"),
        PlacementResult.NotEnoughStone => L.T("Not enough stone, you need a quarry for that"),
        PlacementResult.NoDeposit => L.T("Too far away: quarries need rocks, mines need iron or gold ore"),
        PlacementResult.ForeignLand => L.T("There is a neighbouring village here"),
        _ => throw new ArgumentOutOfRangeException(nameof(result)),
    };

    public static string Describe(SmithyProblem problem) => problem switch
    {
        SmithyProblem.None => "",
        SmithyProblem.Coal => L.T("Waiting: the coal is kept\nfor the winter."),
        SmithyProblem.Iron => L.T("Waiting for iron."),
        SmithyProblem.Wood => L.T("Waiting for wood."),
        SmithyProblem.Full => L.T("There is enough of this in storage."),
        _ => throw new ArgumentOutOfRangeException(nameof(problem)),
    };

    /// <summary>Wood and stone in one line, stone only if needed.</summary>
    public static string Materials(int wood, int stone) => wood == 0 ? L.F($"{stone} stone") : stone > 0 ? L.F($"{wood} wood, {stone} stone") : L.F($"{wood} wood");

    /// <summary>What one item of the selected good costs.</summary>
    public static string Describe(Recipe recipe) => L.F($"{Name(recipe.Output.Resource)}: {recipe.Input.Amount} {Name(recipe.Input.Resource)} each")
        + (recipe.Coal > 0 ? L.F($" and {recipe.Coal} coal") : "");

    public static string Name(StrangerKind kind, bool isFemale) => kind switch
    {
        StrangerKind.Wanderer => isFemale ? L.T("Wanderer", "female") : L.T("Wanderer"),
        StrangerKind.Homeless => isFemale ? L.T("Homeless person", "female") : L.T("Homeless person"),
        StrangerKind.Refugee => L.T("Refugee"),
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    public static string MerchantName(bool isFemale) => isFemale ? L.T("Merchant", "female") : L.T("Merchant");

    /// <summary>Short form for lists.</summary>
    public static string Name(Wish wish) => wish switch
    {
        Wish.Home => L.T("a roof over their head"),
        Wish.Work => L.T("a job"),
        Wish.Food => L.T("full supplies"),
        Wish.Warmth => L.T("coal for the winter"),
        Wish.Protection => L.T("protection by soldiers"),
        Wish.Gold => L.T("a signing gift"),
        _ => throw new ArgumentOutOfRangeException(nameof(wish)),
    };

    /// <summary>What the village needs for a wish with this many residents.</summary>
    public static string Requirement(GameState game, Wish wish, int residents) => wish switch
    {
        Wish.Home => L.T("housing for everyone"),
        Wish.Work => L.T("a job for everyone"),
        Wish.Food => L.F($"{Wishes.MealsPerPerson} meals per head in storage"),
        Wish.Warmth => L.F($"{Provisions.CoalForWinter(game, residents)} coal in storage"),
        Wish.Protection => Wishes.SoldiersNeeded(residents) is var count and > 1 ? L.F($"{count} trained soldiers") : L.T("1 trained soldier"),
        Wish.Gold => L.F($"{Wishes.WelcomeGold} gold in storage"),
        _ => throw new ArgumentOutOfRangeException(nameof(wish)),
    };

    public static string Greeting(StrangerKind kind) => kind switch
    {
        StrangerKind.Wanderer => L.T("God be with you. I am only passing through."),
        StrangerKind.Homeless => L.T("My home burned down. I do not know where to go."),
        StrangerKind.Refugee => L.T("There is nothing left to eat in my village. I could not stay."),
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    public static string Answer(Wish wish) => wish switch
    {
        Wish.Home => L.T("I have been sleeping under the open sky for weeks. A roof over my head, that would be something."),
        Wish.Work => L.T("I do not want to beg. I am looking for honest work."),
        Wish.Food => L.T("I have gone hungry too often. I only go where the storage is full."),
        Wish.Warmth => L.T("I almost froze to death last winter. I need a place where the fire never goes out."),
        Wish.Protection => L.T("Bandits plundered my village. I want to sleep behind soldiers who know their trade."),
        Wish.Gold => L.T("I have debts everywhere. With a little gold in hand I could start over."),
        _ => throw new ArgumentOutOfRangeException(nameof(wish)),
    };

    /// <param name="isMet">Whether the village already fulfils the wish, otherwise it is a promise.</param>
    public static string OfferText(Wish wish, bool isMet) => (wish, isMet) switch
    {
        (Wish.Home, true) => L.T("We have a free bed."),
        (Wish.Home, false) => L.T("I promise you a roof."),
        (Wish.Work, true) => L.T("We have work for you."),
        (Wish.Work, false) => L.T("I promise you work."),
        (Wish.Food, true) => L.T("Our storage is well filled."),
        (Wish.Food, false) => L.T("I promise you a full storage."),
        (Wish.Warmth, true) => L.T("We have coal for the whole winter."),
        (Wish.Warmth, false) => L.T("I promise you a warm fire."),
        (Wish.Protection, true) => L.T("Our soldiers will protect you."),
        (Wish.Protection, false) => L.T("I promise you protection by soldiers."),
        (Wish.Gold, true) => L.F($"I will give you {Wishes.WelcomeGold} gold."),
        (Wish.Gold, false) => L.F($"I promise you {Wishes.WelcomeGold} gold."),
        _ => throw new ArgumentOutOfRangeException(nameof(wish)),
    };

    public static string Describe(Biome biome) => biome switch
    {
        Biome.Grassland => L.T("Grassland village"),
        Biome.Mountains => L.T("Mountain village"),
        Biome.Snow => L.T("Snow village"),
        Biome.Desert => L.T("Desert village"),
        _ => throw new ArgumentOutOfRangeException(nameof(biome)),
    };

    /// <summary>What to expect when founding a village here.</summary>
    public static string DescribeHome(Biome biome) => biome switch
    {
        Biome.Grassland => L.T("The easiest start: fertile fields and much forest. In winter you need coal, and from time to time a summer is too dry."),
        Biome.Snow => L.T("The hardest start: fields yield little, winters eat much coal, and storms are frequent. In return the animals carry warm fur."),
        Biome.Desert => L.T("No winter fire is needed, but hardly any tree grows and droughts are frequent. Fields need a well. You find salt when breaking stone."),
        _ => throw new ArgumentOutOfRangeException(nameof(biome)),
    };

    /// <summary>Why the leader cannot marry this person right now.</summary>
    public static string Describe(MarriageProblem problem) => problem switch
    {
        MarriageProblem.None => "",
        MarriageProblem.NoLeader => L.T("You no longer have a leader."),
        MarriageProblem.TooYoung => L.T("Still a child."),
        MarriageProblem.Married => L.T("Is already married."),
        MarriageProblem.Related => L.T("They are close relatives."),
        MarriageProblem.Unwilling => L.F($"Only marries when content: at least {GameState.WillingContentment:F0} of 100."),
        MarriageProblem.Away => L.T("Both have to be at home and in no squad."),
        MarriageProblem.NoFeast => L.F($"The feast needs {GameState.FeastMeals} meals."),
        _ => throw new ArgumentOutOfRangeException(nameof(problem)),
    };

    /// <summary>Everyone who has led the village. A new family starts after a line break.</summary>
    public static string DescribeReigns(GameState game)
    {
        var text = new System.Text.StringBuilder(L.T("Leaders: "));
        for (int i = 0; i < game.Chronicle.Reigns.Count; i++)
        {
            Reign reign = game.Chronicle.Reigns[i];
            if (i > 0) text.Append(reign.IsFamily ? ", " : L.T(",\nthen without kinship "));
            text.Append(L.F($"{reign.Name} (year {new GameDate(reign.StartTick).Year})"));
        }
        return text.ToString();
    }

    /// <summary>Figures of the whole game for its end or a victory.</summary>
    public static string DescribeChronicle(GameState game) =>
        L.F($"Most residents: {game.Chronicle.MostResidents}\n")
        + L.F($"Persuaded: {game.Chronicle.Recruited}\n")
        + L.F($"Born: {game.Chronicle.Births}\n")
        + L.F($"Died: {game.Chronicle.Deaths}\n")
        + (game.Chronicle.Triumphs.Count > 0 ? L.F($"Goals reached: {string.Join(", ", game.Chronicle.Triumphs.Select(t => Name(t.Goal)))}\n") : "")
        + DescribeReigns(game);

    public static string Name(VictoryGoal goal) => goal switch
    {
        VictoryGoal.Kingdom => L.T("Your own kingdom"),
        VictoryGoal.RichestTown => L.T("The richest town"),
        VictoryGoal.UnitedRealm => L.T("All realms united"),
        _ => throw new ArgumentOutOfRangeException(nameof(goal)),
    };

    public static string Praise(VictoryGoal goal) => goal switch
    {
        VictoryGoal.Kingdom => L.T("A handful of people by a campfire have become a kingdom. You serve nobody, and three villages follow you."),
        VictoryGoal.RichestTown => L.T("Merchants tell of your storage houses in every village. No place in the world is wealthier than yours."),
        VictoryGoal.UnitedRealm => L.T("No foreign banner flies any more. From the snow to the desert everyone stands by you."),
        _ => throw new ArgumentOutOfRangeException(nameof(goal)),
    };

    /// <summary>What a goal requires and how far the player is.</summary>
    public static string DescribeProgress(VictoryGoal goal, VictoryProgress progress) => goal switch
    {
        VictoryGoal.Kingdom => L.F($"Have {GameState.VassalsForKingdom} vassals and serve no lord.\n")
            + L.F($"Vassals: {progress.Vassals} of {GameState.VassalsForKingdom}") + (progress.IsFree ? "" : L.T(", but you serve a lord")),
        VictoryGoal.RichestTown => L.F($"Own the most valuable goods of all villages at {GameState.YearsForRichest} new years in a row, worth at least {GameState.WealthForRichest} gold.\n")
            + L.F($"Your goods: {progress.Wealth} gold.") + " " + (progress.Rival is null ? "" : L.F($"Richest neighbour: {progress.Rival} with {progress.RivalWealth}.") + " ")
            + L.F($"New years so far: {Math.Min(progress.RichYears, GameState.YearsForRichest)} of {GameState.YearsForRichest}"),
        VictoryGoal.UnitedRealm => L.T("Lead a kingdom while no foreign kingdom is left and every village is your vassal or ally.\n")
            + L.F($"Villages on your side: {progress.Bound} of {progress.Villages}. Foreign kingdoms: {progress.Kingdoms}"),
        _ => throw new ArgumentOutOfRangeException(nameof(goal)),
    };

    /// <summary>The name, and what somebody is if they stand above the others.</summary>
    public static string NameWithRank(GameState game, Resident person) =>
        person.IsLeader ? $"{person.Name} ({(person.IsFemale ? L.T("Leader", "female") : L.T("Leader"))})"
        : person == game.Successor ? $"{person.Name} ({(person.IsFemale ? L.T("Successor", "female") : L.T("Successor"))})" : person.Name;

    /// <summary>What somebody does all day, in a word or two.</summary>
    public static string DescribeWork(GameState game, Resident person) =>
        person.IsSick ? L.T("ill")
        : person.IsWounded ? L.T("wounded")
        : person.IsChild ? L.T("child")
        : person.CaravanId != 0 ? L.T("with a caravan")
        : person.CampaignId != 0 ? L.T("on a campaign")
        : person.Soldier != SoldierKind.None ? DescribeSoldier(person)
        : person.IsLevy ? L.T("levy")
        : person.EmployerId is { } id && game.Map.FindStructure(id) is { } employer ? Name(employer.Kind)
        : person.IsLeader ? "" : L.T("no work");

    /// <summary>Wife or husband, children and parents as far as they live here.</summary>
    public static string DescribeFamily(GameState game, Resident person)
    {
        var lines = new List<string>();
        if (person.IsOfRulingFamily && !person.IsLeader) lines.Add(L.T("Belongs to the ruling family"));
        if (game.FindSpouse(person) is { } spouse) lines.Add(L.F($"Married to {spouse.Name}"));
        string[] parents = game.Residents.Where(r => r.Id == person.MotherId || r.Id == person.FatherId).Select(r => r.Name).ToArray();
        if (parents.Length > 0) lines.Add(L.F($"Child of {string.Join(L.T(" and "), parents)}"));
        List<string> children = game.GetChildren(person).Select(c => L.F($"{c.Name} ({c.AgeAt(game.Date)})")).ToList();
        if (children.Count > 0) lines.Add(L.T("Children: ") + string.Join(",\n", children.Chunk(3).Select(line => string.Join(", ", line))));
        return string.Join("\n", lines);
    }

    public static string DescribeMood(float mood) => mood switch
    {
        >= 75 => L.T("very good"),
        >= 60 => L.T("good"),
        >= 45 => L.T("fair"),
        >= 30 => L.T("poor"),
        _ => L.T("desperate"),
    };

    /// <summary>Why you cannot buy your freedom right now.</summary>
    public static string Describe(FreedomProblem problem) => problem switch
    {
        FreedomProblem.ArmyNear => L.T("The lord's army has to leave first."),
        FreedomProblem.NotEnoughGold => L.T("You do not have enough gold to buy your freedom."),
        _ => "",
    };

    public static string Name(TributeLevel level) => level switch
    {
        TributeLevel.None => L.T("None", "tribute"),
        TributeLevel.Low => L.T("Low", "tribute"),
        TributeLevel.Medium => L.T("Medium"),
        TributeLevel.High => L.T("High"),
        _ => throw new ArgumentOutOfRangeException(nameof(level)),
    };

    /// <summary>What the chance of consent is made up of.</summary>
    public static string Describe(Consent consent) =>
        L.F($"What counts: relationship {consent.Relation:+0;-0;0}, reputation {consent.Reputation:+0;-0;0}, charisma {consent.Charisma:+0;-0;0}, your strength {consent.Strength:+0;-0;0}, hardship of the village {consent.Need:+0;-0;0}");

    /// <param name="days">How long the village still refuses to talk after turning you down.</param>
    public static string Describe(NegotiationProblem problem, int days) => problem switch
    {
        NegotiationProblem.None => "",
        NegotiationProblem.LeaderAway => L.T("Your leader has to stand by the village fire for this."),
        NegotiationProblem.AlreadyVassal => L.T("The village is already your vassal."),
        NegotiationProblem.NoOneToTalk => L.T("There is nobody here to talk to right now."),
        NegotiationProblem.TooSoon => L.F($"They refused. Ask again in {InDays(days)}."),
        NegotiationProblem.HasLord => L.T("The village belongs to a foreign kingdom and is loyal to it."),
        NegotiationProblem.Hopeless => L.T("There is no prospect right now. Improve the relationship and your reputation."),
        _ => throw new ArgumentOutOfRangeException(nameof(problem)),
    };

    /// <summary>What the chance of an alliance is made up of.</summary>
    public static string Describe(AllianceInterest interest) =>
        L.F($"For an alliance: relationship {interest.Relation:+0;-0;0}, reputation {interest.Reputation:+0;-0;0}, charisma {interest.Charisma:+0;-0;0}, common enemy {interest.Enemy:+0;-0;0}, trade within a year {interest.Trade:+0;-0;0}");

    /// <param name="days">How long the village still refuses to talk after turning you down.</param>
    public static string Describe(AllianceProblem problem, int days) => problem switch
    {
        AllianceProblem.None or AllianceProblem.AlreadyAllied => "",
        AllianceProblem.LeaderAway => Describe(NegotiationProblem.LeaderAway, days),
        AllianceProblem.OwnVassal => Describe(NegotiationProblem.AlreadyVassal, days),
        AllianceProblem.NoOneToTalk => Describe(NegotiationProblem.NoOneToTalk, days),
        AllianceProblem.TooSoon => Describe(NegotiationProblem.TooSoon, days),
        AllianceProblem.Hopeless => Describe(NegotiationProblem.Hopeless, days),
        AllianceProblem.HasLord => L.T("The village has a lord and cannot decide for itself."),
        AllianceProblem.YouHaveLord => L.T("As long as you have a lord, you cannot enter into alliances."),
        AllianceProblem.Quarrel => L.T("This kingdom is hostile to you right now."),
        AllianceProblem.OtherKingdom => L.T("You are already allied with the other kingdom."),
        AllianceProblem.TooMany => L.F($"More than {Alliance.MaxCount} alliances at a time are not possible."),
        _ => throw new ArgumentOutOfRangeException(nameof(problem)),
    };

    /// <summary>What a village is to you, in a few words.</summary>
    public static string DescribeTie(GameState game, Neighbor village) => village.IsAbandoned ? L.T("abandoned")
        : village.Vassalage is not null ? L.T("your vassal")
        : game.Lord?.KingdomId == village.Id ? L.T("your lord")
        : village.Alliance is not null ? L.T("your ally")
        : game.KingdomOf(village) is { } kingdom && kingdom.CapitalId != village.Id ? L.F($"belongs to {game.FindNeighbor(kingdom.CapitalId)!.Name}")
        : NameRelation(village.Relation);

    public static string DescribeRelation(float relation) => L.F($"{NameRelation(relation)} ({relation:F0} of 100)");

    private static string NameRelation(float relation) => relation switch
    {
        >= 85 => L.T("close friends"),
        >= 70 => L.T("friends"),
        >= 55 => L.T("friendly"),
        >= 40 => L.T("neutral"),
        >= 15 => L.T("cool"),
        _ => L.T("hostile"),
    };

    public static string List(IEnumerable<Resource> resources) => string.Join(", ", resources.Select(Name));

    /// <summary>All goods in a row, for messages.</summary>
    public static string ListInLine(IReadOnlyList<Goods> goods) => List(goods).Replace("\n", " ");

    /// <summary>Why no caravan sets out right now.</summary>
    public static string Describe(CaravanProblem problem) => problem switch
    {
        CaravanProblem.None => "",
        CaravanProblem.NotBuilt => L.T("The trading post is not finished yet."),
        CaravanProblem.Busy => L.T("A caravan from here is already on the road."),
        CaravanProblem.Abandoned => L.T("Nobody lives there any more."),
        CaravanProblem.Winter => L.T("No caravan sets out in winter."),
        CaravanProblem.TooLate => L.T("Too late in the year: it would not be back before winter."),
        CaravanProblem.NoOne => L.T("Not enough residents are healthy and free."),
        CaravanProblem.TooHeavy => L.T("So few people cannot carry that much."),
        CaravanProblem.NotEnoughGoods => L.T("There is no longer that much in storage."),
        CaravanProblem.NotEnoughFood => L.T("There is not enough food in storage for provisions."),
        CaravanProblem.Unreachable => L.T("There is no way to get there."),
        CaravanProblem.Hostile => L.T("They are hostile to you there and only accept gifts."),
        CaravanProblem.NoEscort => L.T("This squad cannot come along right now."),
        _ => throw new ArgumentOutOfRangeException(nameof(problem)),
    };

    /// <summary>What a caravan is doing, to be placed after its destination.</summary>
    public static string Describe(CampaignProblem problem) => problem switch
    {
        CampaignProblem.None => "",
        CampaignProblem.NoSquad => L.T("Choose at least one squad."),
        CampaignProblem.SquadBusy => L.T("One squad cannot come along right now."),
        CampaignProblem.Abandoned => L.T("Nobody lives there any more."),
        CampaignProblem.Winter => L.T("No campaign sets out in winter."),
        CampaignProblem.TooLate => L.T("Too late in the year: you would not\nbe back before winter."),
        CampaignProblem.NotEnoughFood => L.T("There is not enough food in storage for provisions."),
        CampaignProblem.Unreachable => L.T("There is no way to get there."),
        _ => throw new ArgumentOutOfRangeException(nameof(problem)),
    };

    /// <summary>Why no settlers can set out, or why a place is unsuitable.</summary>
    public static string Describe(SettleProblem problem) => problem switch
    {
        SettleProblem.None => "",
        SettleProblem.NoRoom => L.T("There is no room for a village here."),
        SettleProblem.TooCloseToHome => L.T("Too close to your village"),
        SettleProblem.TooCloseToVillage => L.T("Too close to another village"),
        SettleProblem.TooManyVillages => L.T("There is no room for another village in the world."),
        SettleProblem.Taken => L.T("Others were faster."),
        SettleProblem.AlreadyOnTheRoad => L.T("Your last settlers are still on the road."),
        SettleProblem.Winter => L.T("No settlers set out in winter."),
        SettleProblem.TooLate => L.T("Too late in the year: they could not\nprepare for winter any more."),
        SettleProblem.TooFewPeople => L.T("Too few healthy people can leave."),
        SettleProblem.NotEnoughFood => L.T("There is not enough food in storage."),
        SettleProblem.NotEnoughWood => L.T("There is not enough wood in storage."),
        SettleProblem.NotEnoughCoal => L.T("There is not enough coal in storage."),
        SettleProblem.Unreachable => L.T("There is no way to get there."),
        _ => throw new ArgumentOutOfRangeException(nameof(problem)),
    };

    private static string Describe(CampaignState state) => state switch
    {
        CampaignState.Gathering => L.T("Gathering at the storage"),
        CampaignState.Outbound => L.T("On the march"),
        CampaignState.Camping => L.T("Camping outside the village"),
        CampaignState.Returning => L.T("On the way home"),
        _ => throw new ArgumentOutOfRangeException(nameof(state)),
    };

    public static string DescribeWildlife((float Share, int Feeds) wildlife) =>
        L.F($"Game nearby: {wildlife.Share:P0}\nIn the long run the area feeds\nabout {wildlife.Feeds} people.")
        + (wildlife.Share < ScarceWildlife ? L.T("\nThere is too much hunting here!\nFarms feed more people.") : "");

    public static string Describe(CaravanState state) => state switch
    {
        CaravanState.Gathering => L.T("loading the donkeys"),
        CaravanState.Outbound => L.T("on the way there"),
        CaravanState.Resting => L.T("resting"),
        CaravanState.Returning => L.T("on the way back"),
        _ => throw new ArgumentOutOfRangeException(nameof(state)),
    };

    public static string Describe(Caravan caravan) => caravan.IsUnderAttack ? L.T("under attack!") : Describe(caravan.State);

    /// <summary>How long the wood around a woodcutter will last.</summary>
    public static string DescribeForest(int trees) => L.F($"Trees nearby: {trees}") + (trees >= FewTrees ? "" : L.T("\nThe forest is running out. Build the next\nwoodcutter where there are more trees."));

    /// <summary>How dangerous the journey there and back is in total.</summary>
    public static string DescribeDanger(int percent, int bandits) => percent == 0 ? L.T("Danger: none")
        : L.F($"Danger: {(percent < 20 ? L.T("low") : percent < 40 ? L.T("medium") : L.T("high"))} ({percent}%, about {bandits} bandits)");

    /// <summary>How many days ago, for the start of a sentence.</summary>
    public static string DaysAgo(long days) => days == 0 ? L.T("today", "start") : days == 1 ? L.T("yesterday") : L.F($"{days} days ago");

    private static string DescribeLord(string? realm) => realm is null ? "" : L.F($" It belongs to the realm of {realm}.");

    public static string Days(int days) => days == 1 ? L.T("1 day") : L.F($"{days} days");

    public static string Describe(OrderResult result) => result switch
    {
        OrderResult.Ok => "",
        OrderResult.NoLeader => L.T("You no longer have a leader."),
        OrderResult.Unreachable => L.T("There is no way to get there."),
        OrderResult.TooCold => L.T("Too cold! Warm up at the fire first."),
        OrderResult.Refused => L.T("No conversation is possible here any more."),
        OrderResult.Wounded => L.T("Wounded! Recover by the fire first."),
        OrderResult.Routed => L.T("The squad is fleeing and does not listen to you."),
        OrderResult.Travelling => L.T("Nobody takes orders on the road."),
        OrderResult.TooFar => L.T("Too far from the field camp."),
        OrderResult.OwnVassal => L.T("That is your own vassal."),
        OrderResult.Ally => L.T("That is your ally. First you would have to break the alliance."),
        _ => throw new ArgumentOutOfRangeException(nameof(result)),
    };

    public static string Describe(GameState game, Squad squad) => squad switch
    {
        _ when game.FindCampaign(squad.CampaignId) is { State: not CampaignState.Camping } campaign => Describe(campaign.State),
        { IsRouted: true, CampaignId: not 0 } => L.T("Fleeing to the field camp in panic!"),
        { Order: SquadOrder.Retreat, CampaignId: not 0 } => L.T("Retreating to the field camp"),
        { Order: SquadOrder.Attack, CampaignId: not 0 } when game.FindCampaign(squad.CampaignId) is { } c && game.FindNeighbor(c.NeighborId)?.Vassalage is not null => L.T("Fighting the revolt"),
        { Order: SquadOrder.Attack, CampaignId: not 0 } => L.T("Attacking the village"),
        { Order: SquadOrder.Hold, CampaignId: not 0 } when game.FindCampaign(squad.CampaignId) is { } c && game.IsGarrison(c) => L.F($"Guarding {game.FindNeighbor(c.NeighborId)?.Name}"),
        { Order: SquadOrder.Hold, CampaignId: not 0 } => L.T("Camping outside the village"),
        { IsEscorting: true, IsRouted: true } => L.T("Lost heart"),
        { IsEscorting: true } => L.T("Escorting a caravan"),
        { IsRouted: true } => L.T("Fleeing to the fire in panic!"),
        { Order: SquadOrder.Attack } => L.T("Attacking"),
        { Order: SquadOrder.Retreat } => L.T("Retreating to the fire"),
        _ => L.T("Holding position"),
    };

    public static string Describe(News news) => news switch
    {
        ResidentDied death => (!death.WasLeader ? "" : death.IsFemale ? L.T("Your leader ", "female") : L.T("Your leader ")) + death.Name
            + death.Cause switch
            {
                DeathCause.Cold => L.T(" froze to death."),
                DeathCause.WildAnimal => L.T(" was killed by an animal."),
                DeathCause.Bandit => L.T(" was slain by a bandit."),
                DeathCause.Battle => L.T(" fell in battle."),
                DeathCause.OldAge => L.T(" died of old age."),
                DeathCause.Disease => L.T(" died of an illness."),
                _ => L.T(" starved to death."),
            },
        ResidentWounded wounded => L.F($"{wounded.Name} is wounded and has to recover."),
        AnimalsArrived { Kind: AnimalKind.Wolf } wolves => L.F($"{wolves.Count} wolves are prowling around the village! It is safe by the fire."),
        AnimalsArrived => L.T("A bear was seen in the forest. Keep your distance!"),
        AnimalKilled killed => L.F($"{killed.Killer} killed a {(killed.Kind == AnimalKind.Bear ? L.T("bear", "killed") : L.T("wolf", "killed"))}."),
        BanditKilled killed => L.F($"{killed.Killer} killed a bandit."),
        CampPitched => L.T("Bandits have pitched a camp nearby!"),
        TributeDemanded demand => L.F($"A messenger of the bandits demands tribute. You have {Days(demand.Days)}."),
        RaidStarted raid => L.F($"Raid! {(raid.Count == 1 ? L.T("One bandit is coming") : L.F($"{raid.Count} bandits are coming"))} to your village."),
        RaidEnded { Lost.Count: 0 } => L.T("The raid has been repelled! Their camp is now weakly manned."),
        RaidEnded raid => L.F($"The bandits stole {ListInLine(raid.Lost)}."),
        CampDestroyed camp => L.F($"The bandit camp is destroyed! Loot: {ListInLine(camp.Loot)}."),
        SquadRouted { IsEscorting: true } => L.T("The escorts of your caravan are losing heart!"),
        SquadRouted { IsProfessional: true } => L.T("Your soldiers lose heart and flee!"),
        SquadRouted routed => L.F($"{NameSquad(routed.SquadId, false)} loses heart and flees!"),
        SoldierTrained trained => L.F($"{trained.Name} has finished training: {Name(trained.Kind, trained.IsFemale)}."),
        ResidentLeft left => L.F($"{left.Name} was unhappy and has left the village."),
        StrangerArrived { Origin: { } origin } stranger => L.F($"{stranger.Name} is fleeing the famine in {origin} and seeks refuge."),
        NeighborStarves neighbor => L.F($"The people in {neighbor.Village} are starving."),
        NeighborAbandoned neighbor => L.F($"{neighbor.Village} is abandoned. The last people have moved away."),
        SettlersLeft { Ruin: { } ruin } left => L.F($"{People(left.Count)} from {left.Home} set out to settle in the abandoned village of {ruin}."),
        SettlersLeft left => L.F($"{left.Home} has become too small: {People(left.Count)} set out to found a new village."),
        VillageFounded { IsRuin: true } founded => L.F($"Settlers from {founded.Home} live in {founded.Village} again.") + DescribeLord(founded.Lord),
        VillageFounded founded => L.F($"Settlers from {founded.Home} have founded the village of {founded.Village}.") + DescribeLord(founded.Lord),
        DaughterFounded { IsRuin: true } founded => L.F($"Your settlers live in {founded.Village} again. The village is your vassal."),
        DaughterFounded founded => L.F($"Your settlers have founded the village of {founded.Village}. It is your vassal."),
        NeighborRaided { WasRepelled: true, HadHelp: true } raid => L.F($"With your squads {raid.Village} repelled a bandit raid."),
        NeighborRaided { WasRepelled: true } raid => L.F($"{raid.Village} repelled a bandit raid."),
        NeighborRaided raid => L.F($"Bandits plundered {raid.Village}. {(raid.Dead == 1 ? L.T("One person died") : L.F($"{raid.Dead} people died"))}."),
        NeighborVisited { IsFirst: true } visit => L.F($"You are in {visit.Village} and now know its prices."),
        NeighborVisited visit => L.F($"New prices from {visit.Village}."),
        StrangerArrived stranger => L.F($"{Name(stranger.Kind, stranger.IsFemale)} nearby: {stranger.Name}"),
        MerchantArrived merchant => L.F($"{MerchantName(merchant.IsFemale)} {merchant.Name} is waiting by the campfire."),
        CaravanTraded { IsGift: true } gift => L.F($"Your caravan gave {gift.Village} a gift: {ListInLine(gift.Result.Sold)}."),
        CaravanTraded { Result: { Sold.Count: 0, Bought.Count: 0 } } trade => L.F($"Your caravan was in {trade.Village} but did not trade anything."),
        CaravanTraded trade => L.F($"Caravan in {trade.Village}: sold {ListInLine(trade.Result.Sold)} for {trade.Result.Earned} gold, bought {ListInLine(trade.Result.Bought)} for {trade.Result.Spent} gold."),
        CaravanReturned { Cargo.Count: 0 } back => L.F($"The caravan from {back.Village} is back empty-handed."),
        CaravanReturned back => L.F($"The caravan from {back.Village} is back and brings {ListInLine(back.Cargo)}."),
        CaravanAmbushed ambush => L.F($"Ambush! {ambush.Count} bandits attack your caravan to {ambush.Village}."),
        AmbushEnded { Lost.Count: 0 } => L.T("Your caravan has driven off the bandits and moves on."),
        AmbushEnded end => L.F($"The bandits stole {ListInLine(end.Lost)} from your caravan.{(end.TurnsBack ? L.T(" It turns back.") : "")}"),
        CaravanFoundRuin ruin => L.F($"Your caravan found {ruin.Village} abandoned and turns back."),
        CaravanLost lost => L.F($"The caravan to {lost.Village} is lost."),
        CampaignArrived { IsGarrison: true } campaign => L.F($"Your squads are now guarding {campaign.Village}."),
        CampaignArrived campaign => L.F($"Your squads are camping outside {campaign.Village}."),
        CampaignTurnsBack { Reason: TurnBackReason.Provisions } campaign => L.F($"Provisions are running low: your squads head home from {campaign.Village}."),
        CampaignTurnsBack { Reason: TurnBackReason.Winter } campaign => L.F($"Winter is coming: your squads head home from {campaign.Village}."),
        CampaignTurnsBack campaign => L.F($"Nobody can fight outside {campaign.Village} any more. The wounded head home."),
        CampaignReturned { People: 1 } campaign => L.F($"One person is back from the campaign to {campaign.Village}."),
        CampaignReturned campaign => L.F($"The campaign to {campaign.Village} is back, {campaign.People} people have returned."),
        CampaignLost campaign => L.F($"Nobody returns from the campaign to {campaign.Village}."),
        VillageAttacked attack => L.F($"{attack.Village} takes up arms: {(attack.Defenders == 1 ? L.T("one person stands") : L.F($"{attack.Defenders} people stand"))} against you."),
        VillageDefeated defeat => L.F($"Victory! {defeat.Village} surrenders."),
        VillageHeldOut { Captured: 0 } defence => L.F($"The attack on {defence.Village} has failed."),
        VillageHeldOut defence => L.F($"The attack on {defence.Village} has failed. {(defence.Captured == 1 ? L.T("One of your wounded is") : L.F($"{defence.Captured} of your wounded are"))} now captive."),
        VillagePlundered plunder => L.F($"You plunder {plunder.Village}: {ListInLine(plunder.Loot)}."),
        VillageSubjugated subjugated => L.F($"{subjugated.Village} submits and is now your vassal."),
        VillageJoined joined => L.F($"{joined.Village} trusts you and becomes your vassal voluntarily!"),
        RealmFounded realm => L.F($"You have a realm! Your village is now its capital and is called {realm.Name}."),
        TributeReceived tribute => L.F($"Tribute from {string.Join(", ", tribute.Villages)}: {ListInLine(tribute.Goods)}."),
        TributeRefused refused => L.F($"{string.Join(", ", refused.Villages)} {(refused.Villages.Count == 1 ? L.T("refuses") : L.T("refuse"))} to pay tribute!"),
        VassalUnrest { Unrest: Unrest.Rebellious } unrest => L.F($"A revolt is looming in {unrest.Village}!"),
        VassalUnrest unrest => L.F($"{unrest.Village} is unhappy and no longer wants to pay tribute."),
        RevoltStarted revolt => L.F($"Revolt in {revolt.Village}: {People(revolt.Rebels)} {(revolt.Rebels == 1 ? L.T("attacks") : L.T("attack"))} your squads!"),
        RevoltCrushed revolt => L.F($"The revolt in {revolt.Village} has been put down."),
        VassalFreed freed => L.F($"{freed.Village} has risen up and is free again!{(freed.Captured > 0 ? L.F($" Captured there: {People(freed.Captured)}.") : "")}"),
        KingdomFounded kingdom => L.F($"{kingdom.Kingdom} has subjugated {kingdom.Village}. A foreign kingdom has emerged!"),
        KingdomTookVillage kingdom => L.F($"The kingdom of {kingdom.Kingdom} has subjugated {kingdom.Village}."),
        VillageResisted village => L.F($"{village.Village} repelled an attack from {village.Attacker}."),
        KingdomCrushedRevolt kingdom => L.F($"{kingdom.Kingdom} put down a revolt in {kingdom.Village}."),
        KingdomLostVillage kingdom => L.F($"{kingdom.Village} has freed itself from {kingdom.Kingdom}."),
        KingdomFell kingdom => L.F($"The kingdom of {kingdom.Kingdom} has fallen apart."),
        RulerDied { IsChild: true } death => L.F($"{Title(death.Name, death.IsFemale)} of {death.Kingdom} has died at the age of {death.Age}. Their child {death.Heir} inherits the throne."),
        RulerDied death => L.F($"{Title(death.Name, death.IsFemale)} of {death.Kingdom} has died at the age of {death.Age}. {Title(death.Heir, death.IsHeirFemale)} now rules."),
        VassalsLeft { Villages.Count: 1 } left => L.F($"{left.Villages[0]} does not follow the heir and leaves the kingdom of {left.Kingdom}."),
        VassalsLeft left => L.F($"{string.Join(", ", left.Villages)} do not follow the heir and leave the kingdom of {left.Kingdom}."),
        WarDeclared war => L.F($"War! {war.Kingdom} is marching against {war.Enemy}."),
        WarVillageTaken { IsBound: true } war => L.F($"{war.Kingdom} has taken {war.Village} from {war.Enemy}."),
        WarVillageTaken war => L.F($"{war.Kingdom} has defeated {war.Village}. The village no longer belongs to {war.Enemy} and is free."),
        WarCapitalTaken { IsBound: true } war => L.F($"{war.Kingdom} has conquered the capital {war.Capital} and now rules over it."),
        WarCapitalTaken war => L.F($"{war.Kingdom} has conquered the capital {war.Capital}."),
        WarAttackRepelled war => L.F($"{war.Village} repelled the army from {war.Kingdom}."),
        WarEnded { IsClear: true } war => L.F($"Peace: {war.Loser} pays gold to {war.Winner} and gives up."),
        WarEnded war => L.F($"{war.Winner} and {war.Loser} are tired of war and make peace."),
        BecameVassal lord => L.F($"Your village is now a vassal of {lord.Kingdom}. Tribute: {Name(lord.Tribute)}."),
        TributePaid { Goods.Count: 0 } tribute => L.F($"{tribute.Kingdom} finds nothing to take from you."),
        TributePaid tribute => L.F($"Tribute to {tribute.Kingdom}: {ListInLine(tribute.Goods)}."),
        TributeEased tribute => L.F($"A quiet year: {tribute.Kingdom} demands less tribute. New: {Name(tribute.Tribute)}."),
        GuardsArrived guards => L.F($"{guards.Kingdom} sends you {People(guards.Count)} against the bandits."),
        RoseAgainstLord lord => L.F($"Revolt! Your village no longer obeys {lord.Kingdom}."),
        BecameFree { Reason: FreedomReason.Ransom } lord => L.F($"Your village is free again! {lord.Kingdom} keeps the peace for a year."),
        BecameFree { Reason: FreedomReason.LordTooWeak } lord => L.F($"Your village is free again! {lord.Kingdom} has no army left."),
        BecameFree => L.T("Your village is free again!"),
        EnvoyArrived envoy => L.F($"An envoy from {envoy.Kingdom} is waiting by the campfire for your answer."),
        InvasionAnnounced army => L.F($"{army.Kingdom} is gathering {People(army.Size)} against you. They arrive in about {InDays(army.Days)}."),
        InvasionStarted army => L.F($"An army from {army.Kingdom} has set out, {People(army.Size)}. Arrival in about {InDays(army.Days)}."),
        InvasionCalledOff army => L.F($"{army.Kingdom} has called off the attack on your village."),
        InvasionArrived army => L.F($"The army from {army.Kingdom} is attacking your village!"),
        InvasionRepelled army => L.F($"Victory! The army from {army.Kingdom} flees.{(army.Captives > 0 ? L.F($" Captured: {People(army.Captives)}.") : "")}"),
        VillageSacked sack => L.F($"The army from {sack.Kingdom} has plundered your village: {ListInLine(sack.Lost)}."),
        VassalThreatened army => L.F($"An army from {army.Kingdom} is marching against your vassal {army.Village}. Arrival in about {InDays(army.Days)}."),
        VassalDefended { HadHelp: true } vassal => L.F($"{vassal.Village} and your squads repelled the attack from {vassal.Kingdom}."),
        VassalDefended vassal => L.F($"{vassal.Village} repelled the attack from {vassal.Kingdom} alone."),
        VassalTaken vassal => L.F($"{vassal.Kingdom} has taken {vassal.Village} from you."),
        AllianceMade ally => L.F($"{ally.Village} is now your ally. You help each other in danger."),
        AllianceEnded { Reason: AllianceEnd.Broken } ally => L.F($"You have broken the alliance with {ally.Village}. Word gets around."),
        AllianceEnded { Reason: AllianceEnd.Distrust } ally => L.F($"{ally.Village} no longer relies on you and ends the alliance."),
        AllianceEnded { Reason: AllianceEnd.Conquered } ally => L.F($"{ally.Village} belongs to a kingdom now. Your alliance is over."),
        AllianceEnded { Reason: AllianceEnd.YouHaveLord } ally => L.F($"You have a lord now. Your alliance with {ally.Village} is over."),
        AllianceEnded ally => L.F($"{ally.Village} is abandoned. You have lost an ally."),
        AllianceOffered offer => L.F($"A messenger from {offer.Village} offers you an alliance by the campfire."),
        HelpRequested plea => L.F($"A messenger from {plea.Village} asks for help by the campfire. Attack in about {InDays(plea.Days)}."),
        HelpRefused plea => L.F($"You refuse to help {plea.Village}. They will remember that."),
        DangerPassed plea => L.F($"{plea.Village} is no longer in danger. They thank you for your promise."),
        AllyHelped ally => L.F($"You kept your word: {ally.Village} thanks your squads, and people speak well of you."),
        AllyLetDown { WasLate: true } ally => L.F($"Your squads came too late for {ally.Village}."),
        AllyLetDown ally => L.F($"You promised help, but {ally.Village} stood alone. Word gets around."),
        AlliesArrived allies => L.F($"Your ally {allies.Village} sends you {People(allies.Count)}. They follow your orders until the danger is over."),
        AllyThreatened army => L.F($"An army from {army.Kingdom} is gathering against your ally {army.Village}. Attack in about {InDays(army.Days)}."),
        AllyDefended { HadHelp: true } ally => L.F($"{ally.Village} and your squads repelled the attack from {ally.Kingdom}."),
        AllyDefended ally => L.F($"{ally.Village} repelled the attack from {ally.Kingdom} alone."),
        KingdomsAllied pact => L.F($"Your realm is too strong for them: {pact.First} and {pact.Second} stand together against you."),
        KingdomsParted pact => L.F($"The pact between {pact.First} and {pact.Second} is over."),
        LevyArrived levy => L.F($"{levy.Village} sends you {People(levy.Count)} for your squads."),
        LevyWentHome levy => L.F($"{(levy.Count == 1 ? L.T("One person goes") : L.F($"{levy.Count} people go"))} home to {levy.Village}."),
        LevyFallen levy => L.F($"{levy.Name} will never return to {levy.Village}. They resent you for it there."),
        LevyStayed levy => L.F($"{levy.Village} is abandoned. {(levy.Count == 1 ? L.T("One person from there stays") : L.F($"{levy.Count} people from there stay"))} with you."),
        VillageSpared spared => L.F($"You spare {spared.Village} and head home."),
        LootBrought loot => L.F($"Loot from {loot.Village} in storage: {ListInLine(loot.Loot)}."),
        CaptivesTaken captives => L.F($"{(captives.Count == 1 ? L.T("One captive") : L.F($"{captives.Count} captives"))} from {captives.Village} {(captives.Count == 1 ? L.T("comes") : L.T("come"))} along."),
        CaptivesFreed freed => L.F($"{(freed.Count == 1 ? L.T("One of your people is") : L.F($"{freed.Count} of your people are"))} free again in {freed.Village}."),
        CaptiveWentHome home => L.F($"{home.Name} was held captive for ten days and may return home to {home.Village}."),
        CaptiveEscaped escape => L.F($"{escape.Name} from {escape.Village} has escaped from captivity."),
        CaptiveStayed stayed => L.F($"Nobody paid the ransom for {stayed.Name}. {stayed.Name} stays in {stayed.Village} forever."),
        PromiseEnded { WasKept: true } promise => L.F($"Promise kept: {promise.Name} is grateful to you."),
        PromiseEnded promise => L.F($"Promise broken: {promise.Name} is disappointed."),
        LeaderSucceeded { IsFamily: true } leader => L.F($"{leader.Name} inherits the leadership of your village."),
        CoupleMarried { IsLeaderWedding: true } couple => L.F($"{couple.Name} and {couple.Partner} are married! The whole village celebrates."),
        CoupleMarried couple => L.F($"{couple.Name} and {couple.Partner} are married."),
        ChildBorn child => child.IsFemale ? L.F($"A daughter is born: {child.Name}, child of {child.Mother} and {child.Father}.") : L.F($"A son is born: {child.Name}, child of {child.Mother} and {child.Father}."),
        ChildGrewUp child => L.F($"{child.Name} has grown up and can work now."),
        EpidemicStarted epidemic => L.F($"An illness is spreading! {epidemic.Name} was the first to fall ill. A healer would help."),
        EpidemicOver { Deaths: 0 } => L.T("The illness is over. Everyone has recovered."),
        EpidemicOver epidemic => L.F($"The illness is over. It has cost {People(epidemic.Deaths)}."),
        FireBrokeOut fire => L.F($"Fire! Burning: {Name(fire.Kind)}. Everyone nearby runs to put it out."),
        FireExtinguished fire => L.F($"The fire is out. Saved: {Name(fire.Kind)}."),
        BuildingBurnedDown fire => L.F($"Burned down: {Name(fire.Kind)}."),
        DroughtStarted => L.T("A drought! Fields without a well nearby will yield less this year."),
        StormIsNear => L.T("A snowstorm is coming tomorrow. Keep everyone close to the fire!"),
        StormStarted storm => L.F($"Snowstorm! For {Days(storm.Days)} it is twice as cold and the fire burns twice the coal."),
        GoalReached reached => L.F($"Goal reached: {Name(reached.Goal)}!"),
        LeaderSucceeded leader => L.F($"{leader.Name} now leads your village."),
        WinterIsNear { DaysOfCoal: >= GameDate.DaysPerYear } winter => L.F($"Winter comes in {winter.Days} days. ") + L.T("Is there enough food?"),
        WinterIsNear winter => L.F($"Winter comes in {winter.Days} days. ")
            + (winter.DaysOfCoal < GameDate.DaysPerSeason ? L.F($"The coal only lasts for {winter.DaysOfCoal} of {GameDate.DaysPerSeason} days!") : L.T("Is there enough food?")),
        WinterSurvived winter => L.F($"Your village has survived winter {winter.Year}!"),
        _ => throw new ArgumentOutOfRangeException(nameof(news)),
    };

    public static string DescribeActivity(Resident resident) => resident.Activity switch
    {
        Activity.Idle => L.T("Resting"),
        Activity.Strolling => L.T("Going for a walk"),
        Activity.GoingToEat => L.T("Going to the storage to eat"),
        Activity.Eating => L.T("Eating"),
        Activity.GoingToFire => L.T("Going to the fire"),
        Activity.Warming => L.T("Warming up at the fire"),
        Activity.FollowingOrder => L.T("Following your order"),
        Activity.AwaitingOrder => L.T("Awaiting your order"),
        Activity.Fleeing => L.T("Fleeing to the fire"),
        Activity.Fighting or Activity.FollowingAttackOrder => L.T("Fighting"),
        Activity.GoingToRest or Activity.Resting => L.T("Recovering by the fire"),
        Activity.Marching => L.T("Marching with the squad"),
        Activity.OnGuard => L.T("Standing guard"),
        Activity.GoingToTrain or Activity.Training => L.T("Training in front of the barracks"),
        Activity.GoingToCaravan => L.T("Going to the trading post"),
        Activity.Loading => L.T("Loading a donkey for the journey"),
        Activity.Travelling => L.T("On the road with a caravan"),
        Activity.Bartering => L.T("Trading in a neighbouring village"),
        Activity.Down => L.T("Lies wounded on the ground"),
        Activity.GoingToTalk => L.T("Going to a conversation"),
        Activity.Talking => L.T("Having a conversation"),
        Activity.GoingToWork or Activity.Working => Describe(resident.Task.Kind),
        _ => throw new ArgumentOutOfRangeException(nameof(resident)),
    };

    private static string Describe(TaskKind task) => task switch
    {
        TaskKind.None => L.T("Working"),
        TaskKind.ChopTree => L.T("Felling a tree"),
        TaskKind.Hunt => L.T("Hunting"),
        TaskKind.Sow => L.T("Sowing grain"),
        TaskKind.Harvest => L.T("Harvesting grain"),
        TaskKind.FetchInput => L.T("Fetching raw materials"),
        TaskKind.Produce => L.T("Processing raw materials"),
        TaskKind.Deliver => L.T("Bringing goods to storage"),
        TaskKind.Build => L.T("Helping at the construction site"),
        TaskKind.BreakStone => L.T("Breaking stone"),
        TaskKind.MineIron => L.T("Mining iron"),
        TaskKind.MineGold => L.T("Mining gold"),
        TaskKind.Extinguish => L.T("Putting out the fire"),
        TaskKind.Heal => L.T("Caring for a patient"),
        _ => throw new ArgumentOutOfRangeException(nameof(task)),
    };
}
