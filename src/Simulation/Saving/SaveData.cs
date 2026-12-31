using Crownless.Simulation.Combat;
using Crownless.Simulation.Economy;
using Crownless.Simulation.People;
using Crownless.Simulation.Realms;
using Crownless.Simulation.Recruiting;
using Crownless.Simulation.Trade;
using Crownless.Simulation.Victory;
using Crownless.Simulation.World;

namespace Crownless.Simulation.Saving;

// Structure of the save file. Changes here need a new version number in SaveSerializer.

internal sealed record SaveData(int Version, long Tick, MapData? Map, VillageData? Village);

internal sealed record MapData(int Seed, int Width, int Height, int StartX, int StartY, string? Tiles, string? Biomes);

/// <param name="Food">Only in version 2, later replaced by <paramref name="Stock"/>.</param>
internal sealed record VillageData(
    int? Food, int[]? Stock, int FuelTicks, ulong Random, int NextResidentId, int NextStructureId,
    StructureData[]? Structures, ResidentData[]? Residents,
    float Reputation, int TalkPartnerId, StrangerData[]? Strangers, Promise[]? Promises,
    int SuccessorId, ChronicleData? Chronicle, int NextAnimalId, AnimalData[]? Animals, SquadData[]? Squads,
    BanditData[]? Bandits, CampData? Camp, long NextCampTick,
    MerchantData? Merchant, long NextMerchantTick, int SaltedMeals, bool PaysSoldiers, NeighborData[]? Neighbors, int ArrivalsReplaced,
    CaravanData[]? Caravans, float[]? Wildlife, CampaignData[]? Campaigns,
    DefenderData[]? Defenders, CaptiveData[]? Captives, RealmData? Realm,
    KingdomData[]? Kingdoms, EnvoyData? Envoy, InvasionData? Invasion, long TruceTick, long NextFoundingTick, LordData? Lord, WarData[]? Wars, SettlersData[]? Settlers,
    PleaData? Plea, MessengerData? Messenger, bool HasPact,
    ulong Fate, DisasterData? Disasters);

internal sealed record DisasterData(bool AreEnabled, bool IsEpidemic, int EpidemicDeaths, long StormTick, long DroughtYear);

internal sealed record ReignData(string? Name, bool IsFemale, long StartTick, bool IsFamily);

internal sealed record ChronicleData(int MostResidents, int Recruited, int Deaths, int Births, ReignData[]? Reigns, Triumph[]? Triumphs, int RichYears);

internal sealed record StructureData(
    StructureKind Kind, int X, int Y, int Id, WorkPriority Priority, int WorkDone, FieldState[]? Fields, Resource? Product, float Fire, float Damage);

internal sealed record ResidentData(
    int Id, string? Name, bool IsLeader, int Look, long BornTick, Trait[]? Traits,
    float Satiety, float Warmth, float Health, float Contentment,
    Activity Activity, int WaitTicks, int X, int Y, int[]? Path, int StepElapsed, int StepDuration,
    int? EmployerId, TaskData? Task, GoodsData? Carrying, int Charisma, bool IsFemale, int ToolUses,
    bool IsWounded, int TargetId, int AttackCooldown, int SquadId, int PostX, int PostY, Weapon Weapon, int Leadership, SoldierKind Soldier, int Training, DeathCause? KilledBy,
    bool IsPaid, int ClothesTicks, bool HasSaltedFood, int CaravanId, bool IsEscort, int CampaignId, int LevyOf,
    bool IsChild, int MotherId, int FatherId, int SpouseId, bool IsOfRulingFamily, int Administration, int SickTicks, long ImmuneUntilTick);

internal sealed record StrangerData(
    ResidentData? Person, StrangerKind Kind, Wish Wish, int CampX, int CampY, long LeavesTick,
    bool IsWishKnown, bool HasEaten, int FailedOffers, bool IsLeaving, string? Origin);

/// <param name="Plots">Building plots as alternating X and Y values, the first <paramref name="HouseCount"/> are built on.</param>
internal sealed record NeighborData(
    int Id, string? Name, Biome Biome, int X, int Y, int[]? Plots, int HouseCount, int Residents, int ResidentsAtNewYear, int[]? Stock,
    float Mood, float Harvest, int HungryDays, VisitData? LastVisit, float Relation, long? LastRaidTick, BattleData? Battle, int WoundedFighters, VassalageData? Vassalage, long NextTalkTick, FealtyData? Fealty, float? AllianceTrust);

internal sealed record VassalageData(float Loyalty, TributeLevel Gold, TributeLevel Goods, TributeLevel Troops, Unrest KnownUnrest);

internal sealed record RealmData(string? Name, int Color);

internal sealed record FealtyData(int LordId, VassalageData? Bond);

internal sealed record KingdomData(
    int CapitalId, int Color, TributeLevel Tribute, long NextConquestTick, long PeaceUntilTick, bool IsAngry, int Payments, int Delays, MarchData? March, long NextWarTick, RulerData? Ruler);

internal sealed record RulerData(string? Name, bool IsFemale, long BornTick, RulerData? Heir);

/// <param name="Route">X and Y in turn.</param>
/// <param name="Contingents">Village and number of people in turn.</param>
internal sealed record MarchData(int VillageId, bool IsWar, long StartsTick, int[]? Route, int[]? Contingents, int Step, int StepElapsed, bool IsReturning);

/// <param name="Plots">X and Y in turn, like <paramref name="Route"/>.</param>
internal sealed record SettlersData(int HomeId, int Count, int X, int Y, int[]? Plots, int RuinId, int[]? Route, int Step, int StepElapsed, int[]? Supplies);

internal sealed record WarData(WarSideData? Attacker, WarSideData? Defender, long StartTick);

internal sealed record WarSideData(int KingdomId, float Weariness, long NextMarchTick);

internal sealed record EnvoyData(
    ResidentData? Person, int KingdomId, GoodsData[]? Demand, GoodsData[]? Gift, int ArmySize, long LeavesTick, bool IsWaiting, bool IsLeaving);

internal sealed record PleaData(int VillageId, int KingdomId, int Strength, long StrikesTick, PleaState State);

internal sealed record MessengerData(ResidentData? Person, int VillageId, bool IsOffer, long LeavesTick, bool IsWaiting, bool IsLeaving);

/// <param name="Route">Alternating X and Y values.</param>
internal sealed record InvasionData(int KingdomId, int Size, InvasionState State, long StartsTick, int[]? Route, int AttackTicks, int SiegeTicks, bool IsPunishment);

internal sealed record LordData(int KingdomId, TributeLevel Tribute, long NextEasingTick);

internal sealed record BattleData(int CampaignId, int Defenders, bool IsWon, int QuietTicks, bool IsRevolt);

internal sealed record DefenderData(
    int Id, int NeighborId, float Health, int WaitTicks, int X, int Y, int[]? Path, int StepElapsed, int StepDuration,
    int TargetId, int AttackCooldown, DefenderState State, Weapon Weapon, int Look, bool IsFemale, int PostX, int PostY, bool IsInvader);

internal sealed record CaptiveData(ResidentData? Person, bool IsOurs, int NeighborId, int CampaignId, long EndTick, int Refusals);

internal sealed record VisitData(long Tick, int Residents, int[]? Stock);

/// <param name="Route">Alternating X and Y values.</param>
internal sealed record CaravanData(
    int Id, int NeighborId, int Carriers, GoodsData[]? Load, GoodsData[]? Purchases, int Gold, bool IsGift, int EscortId,
    CaravanState State, int WaitTicks, int[]? Cargo, int[]? Provisions, int[]? Route, int AmbushStep, int AmbushSize, int[]? Stolen);

/// <param name="Route">Alternating X and Y values.</param>
internal sealed record CampaignData(int Id, int NeighborId, CampaignState State, int WaitTicks, int[]? Provisions, int[]? Route, int[]? Cargo);

internal sealed record MerchantData(ResidentData? Person, int[]? Stock, long LeavesTick, bool IsTrading, bool IsLeaving);

internal sealed record AnimalData(
    int Id, AnimalKind Kind, float Health, int WaitTicks, int X, int Y, int[]? Path, int StepElapsed, int StepDuration,
    int TargetId, int AttackCooldown, int HomeX, int HomeY, long LeavesTick, bool IsLeaving);

internal sealed record SquadData(int Id, SquadOrder Order, int X, int Y, int TargetId, float Morale, bool IsRouted, bool IsProfessional, int CaravanId, int CampaignId, int VassalId);

internal sealed record BanditData(
    int Id, float Health, int WaitTicks, int X, int Y, int[]? Path, int StepElapsed, int StepDuration,
    int TargetId, int AttackCooldown, BanditState State, int Look, GoodsData? Carrying, int SearchTicks, int CaravanId);

internal sealed record CampData(
    int X, int Y, int[]? Loot, int[]? Plundered, long NextRaidTick, GoodsData[]? Demand, bool HasRefused, int RaidSize, int EmptyDays, int Payments);

internal sealed record TaskData(TaskKind Kind, int StructureId, int X, int Y);

internal sealed record GoodsData(Resource Resource, int Amount);
