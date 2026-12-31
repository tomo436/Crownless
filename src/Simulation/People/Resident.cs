using Crownless.Simulation.Combat;
using Crownless.Simulation.Economy;
using Crownless.Simulation.Time;
using Crownless.Simulation.World;

namespace Crownless.Simulation.People;

// The order of these enumerations is stored in save games. Add new entries only at the end.

public enum Trait : byte
{
    /// <summary>Works faster.</summary>
    Diligent,
    Brave,
    Greedy,
    /// <summary>Hunger and cold do more harm.</summary>
    Sickly,
}

public enum Activity : byte
{
    Idle,
    Strolling,
    GoingToEat,
    Eating,
    GoingToFire,
    Warming,
    GoingToWork,
    Working,
    /// <summary>Goes wherever the player sends them.</summary>
    FollowingOrder,
    /// <summary>Waits at the destination for the next order.</summary>
    AwaitingOrder,
    GoingToTalk,
    Talking,
    /// <summary>Runs from an animal to the fire and waits there.</summary>
    Fleeing,
    Fighting,
    /// <summary>Attacks because the player ordered it.</summary>
    FollowingAttackOrder,
    GoingToRest,
    /// <summary>Recovers from a wound.</summary>
    Resting,
    /// <summary>Walks to their place with the squad.</summary>
    Marching,
    OnGuard,
    GoingToTrain,
    /// <summary>Trains as a recruit in front of the barracks.</summary>
    Training,
    GoingToCaravan,
    /// <summary>Loads the donkey at the trading post and waits for the others.</summary>
    Loading,
    /// <summary>On the road with a caravan.</summary>
    Travelling,
    /// <summary>In a neighbouring village with a caravan.</summary>
    Bartering,
    /// <summary>Lies wounded in a contested village.</summary>
    Down,
}

public enum Weapon : byte
{
    /// <summary>Fights with whatever is at hand.</summary>
    None,
    Bow,
    Sword,
}

public enum TaskKind : byte
{
    None,
    ChopTree,
    Hunt,
    Sow,
    Harvest,
    FetchInput,
    Produce,
    Deliver,
    Build,
    BreakStone,
    MineIron,
    MineGold,
    /// <summary>Throws water on a burning building.</summary>
    Extinguish,
    /// <summary>Cares for someone who is ill or wounded.</summary>
    Heal,
    /// <summary>Shears a sheep near the pasture.</summary>
    Shear,
}

/// <summary>A single step of work.</summary>
/// <param name="StructureId">Affected building, the patient when healing, otherwise 0.</param>
/// <param name="Target">Affected tile, for example the tree or field.</param>
public readonly record struct WorkTask(TaskKind Kind, int StructureId = 0, TilePos Target = default);

/// <summary>A resident. All needs range from 0 (bad) to 100 (good).</summary>
public sealed class Resident : Creature
{
    public const float MaxNeed = 100f;

    public Resident() => Health = MaxNeed;

    public override float MaxHealth => MaxNeed;

    /// <summary>People age two years per game year.</summary>
    public const int LifeYearsPerYear = 2;

    /// <summary>From this age on people work, fight, marry and can lead the village.</summary>
    public const int AdultAge = 16;

    public required string Name { get; init; }
    public bool IsFemale { get; init; }
    public bool IsLeader { get; internal set; }

    /// <summary>Number of the figure, interpreted only by the presentation.</summary>
    public int Look { get; init; }

    /// <summary>Tick of birth, negative before the start of the game.</summary>
    public long BornTick { get; init; }

    /// <summary>Too young to work or fight. Children eat half as much and nobody attacks them.</summary>
    public bool IsChild { get; internal set; }

    /// <summary>Numbers of the parents, 0 if they never lived here.</summary>
    public int MotherId { get; init; }
    public int FatherId { get; init; }

    /// <summary>Descends from the leader who founded the ruling family, or is that leader.</summary>
    public bool IsOfRulingFamily { get; internal set; }

    /// <summary>Number of the wife or husband, or 0.</summary>
    public int SpouseId { get; internal set; }

    /// <summary>Persuasiveness from 1 to 10. Only counts for the leader.</summary>
    public int Charisma { get; init; } = 5;

    /// <summary>How well they encourage fighters, from 1 to 10. Only counts for the leader.</summary>
    public int Leadership { get; init; } = 5;

    /// <summary>How well they organise the work of the village, from 1 to 10. Only counts for the leader.</summary>
    public int Administration { get; init; } = 5;

    public IReadOnlyList<Trait> Traits { get; init; } = [];

    public float Satiety { get; internal set; } = MaxNeed;
    public float Warmth { get; internal set; } = MaxNeed;
    public float Contentment { get; internal set; } = 70f;

    public Activity Activity { get; internal set; }

    /// <summary>Building the resident is currently employed in.</summary>
    public int? EmployerId { get; internal set; }

    public WorkTask Task { get; internal set; }

    /// <summary>Too badly hurt after a fight to work or fight.</summary>
    public bool IsWounded { get; internal set; }

    /// <summary>Ticks until the illness is over, 0 if healthy.</summary>
    public int SickTicks { get; internal set; }

    /// <summary>Ill people rest by the fire and can infect others.</summary>
    public bool IsSick => SickTicks > 0;

    /// <summary>Whoever has survived an illness does not catch it again until then.</summary>
    internal long ImmuneUntilTick { get; set; }

    /// <summary>Neither wounded nor ill.</summary>
    public bool IsFit => !IsWounded && !IsSick;

    /// <summary>A healthy adult of the village without any other duty, who can work or be called up.</summary>
    internal bool IsAvailable => this is { IsLeader: false, IsChild: false, IsFit: true, SquadId: 0, CaravanId: 0, CampaignId: 0, Soldier: SoldierKind.None, IsLevy: false };

    /// <summary>Who killed them in combat, until they are buried in the next tick.</summary>
    internal DeathCause? KilledBy { get; set; }

    /// <summary>Squad they currently belong to, otherwise 0.</summary>
    public int SquadId { get; internal set; }

    /// <summary>Caravan they currently belong to, otherwise 0.</summary>
    public int CaravanId { get; internal set; }

    /// <summary>Escorts the caravan as an armed guard and leads no donkey.</summary>
    public bool IsEscort { get; internal set; }

    /// <summary>Campaign they currently belong to, otherwise 0. The wounded stay with it until it returns home.</summary>
    public int CampaignId { get; internal set; }

    /// <summary>Away with a caravan or campaign. Nobody can reach them until they are back.</summary>
    public bool IsTravelling { get; internal set; }

    /// <summary>Their tile in the squad.</summary>
    internal TilePos Post { get; set; }

    public Weapon Weapon { get; internal set; }

    /// <summary>Professional soldiers do not work and cost pay or eat twice as much.</summary>
    public SoldierKind Soldier { get; internal set; }

    /// <summary>Vassal that sent them as tribute, or 0. Such a person is not counted as a resident and does not work.</summary>
    public int LevyOf { get; internal set; }

    public bool IsLevy => LevyOf != 0;

    /// <summary>Has been paid today and therefore eats normally.</summary>
    public bool IsPaid { get; internal set; }

    /// <summary>Ticks a recruit has already trained.</summary>
    internal int Training { get; set; }

    public bool IsTrainedSoldier => Soldier != SoldierKind.None && Training >= Barracks.TrainingTicks;

    /// <summary>Training progress from 0 to 1.</summary>
    public float TrainingProgress => Training / (float)Barracks.TrainingTicks;

    /// <summary>Remaining work steps with the tool, 0 without a tool.</summary>
    public int ToolUses { get; internal set; }

    /// <summary>Winter ticks their warm clothing still lasts, 0 without clothing.</summary>
    public int ClothesTicks { get; internal set; }

    /// <summary>Whether their last meal was salted.</summary>
    public bool HasSaltedFood { get; internal set; }

    /// <summary>Goods in hand.</summary>
    public Goods? Carrying { get; internal set; }

    public int AgeAt(GameDate date) => (int)((date.Tick - BornTick) * LifeYearsPerYear / GameDate.TicksPerYear);
}
