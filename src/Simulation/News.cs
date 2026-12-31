using Crownless.Simulation.Combat;
using Crownless.Simulation.Economy;
using Crownless.Simulation.People;
using Crownless.Simulation.Realms;
using Crownless.Simulation.Recruiting;
using Crownless.Simulation.Trade;

namespace Crownless.Simulation;

/// <summary>Something the player should learn about.</summary>
public abstract record News;

/// <summary>You have reached a goal and may keep playing.</summary>
public sealed record GoalReached(Victory.VictoryGoal Goal) : News;

public enum DeathCause
{
    Hunger,
    Cold,
    WildAnimal,
    Bandit,
    /// <summary>Fell while attacking a village.</summary>
    Battle,
    OldAge,
    Disease,
}

/// <param name="Name">The first person to fall ill.</param>
public sealed record EpidemicStarted(string Name) : News;

public sealed record EpidemicOver(int Deaths) : News;

public sealed record FireBrokeOut(int StructureId, World.StructureKind Kind) : News;

public sealed record FireExtinguished(World.StructureKind Kind) : News;

public sealed record BuildingBurnedDown(World.StructureKind Kind) : News;

/// <summary>The harvest will be poor unless the fields are watered.</summary>
public sealed record DroughtStarted : News;

/// <summary>Comes the next day.</summary>
public sealed record StormIsNear : News;

public sealed record StormStarted(int Days) : News;

public sealed record ResidentDied(string Name, bool IsFemale, bool WasLeader, DeathCause Cause) : News;

public sealed record ResidentWounded(string Name) : News;

public sealed record AnimalsArrived(AnimalKind Kind, int Count) : News;

public sealed record AnimalKilled(AnimalKind Kind, string Killer) : News;

public sealed record BanditKilled(string Killer) : News;

/// <summary>Bandits have pitched a camp far outside the village.</summary>
public sealed record CampPitched : News;

/// <summary>A messenger demands tribute and threatens a raid.</summary>
public sealed record TributeDemanded(int Days) : News;

public sealed record RaidStarted(int Count) : News;

/// <param name="Lost">What the bandits took, empty after a repelled raid.</param>
public sealed record RaidEnded(IReadOnlyList<Goods> Lost) : News;

public sealed record CampDestroyed(IReadOnlyList<Goods> Loot) : News;

/// <summary>A squad has lost heart and flees to the fire.</summary>
public sealed record SquadRouted(int SquadId, bool IsProfessional, bool IsEscorting = false) : News;

/// <summary>A recruit has finished training and received a weapon.</summary>
public sealed record SoldierTrained(string Name, bool IsFemale, Combat.SoldierKind Kind) : News;

/// <summary>Someone was too unhappy and has left the village.</summary>
public sealed record ResidentLeft(string Name) : News;

public sealed record StrangerArrived(string Name, bool IsFemale, StrangerKind Kind, string? Origin) : News;

/// <summary>A merchant stands by the campfire and trades.</summary>
public sealed record MerchantArrived(string Name, bool IsFemale) : News;

/// <summary>A neighbouring village has had too little to eat for days.</summary>
public sealed record NeighborStarves(string Village) : News;

public sealed record NeighborAbandoned(string Village) : News;

/// <param name="Ruin">The abandoned village they are going to, or null if they found a new one.</param>
public sealed record SettlersLeft(string Home, int Count, string? Ruin) : News;

/// <param name="IsRuin">An abandoned village is inhabited again.</param>
/// <param name="Lord">The realm it belongs to from the start, or null.</param>
public sealed record VillageFounded(string Village, string Home, bool IsRuin, string? Lord) : News;

/// <summary>Your own settlers have arrived. The village is your vassal.</summary>
public sealed record DaughterFounded(string Village, bool IsRuin) : News;

/// <summary>Bandits have raided a neighbouring village.</summary>
/// <param name="HadHelp">Your squads stationed there joined the fight.</param>
public sealed record NeighborRaided(string Village, bool WasRepelled, int Dead, bool HadHelp) : News;

/// <summary>The leader has seen the supplies and prices of a neighbouring village.</summary>
public sealed record NeighborVisited(string Village, bool IsFirst) : News;

/// <summary>A caravan has reached its destination and traded.</summary>
public sealed record CaravanTraded(string Village, CaravanResult Result, bool IsGift) : News;

/// <param name="Cargo">Everything it brought to storage, including gold.</param>
public sealed record CaravanReturned(string Village, IReadOnlyList<Goods> Cargo) : News;

/// <summary>Highwaymen attack a caravan.</summary>
public sealed record CaravanAmbushed(string Village, int Count) : News;

/// <param name="Lost">What the highwaymen took, empty after a repelled ambush.</param>
/// <param name="TurnsBack">Without cargo and gold the rest of the journey is not worthwhile.</param>
public sealed record AmbushEnded(string Village, IReadOnlyList<Goods> Lost, bool TurnsBack) : News;

/// <summary>The destination was abandoned on the way. The caravan turns back with its cargo.</summary>
public sealed record CaravanFoundRuin(string Village) : News;

/// <summary>Nobody from the caravan is alive, its cargo is lost.</summary>
public sealed record CaravanLost(string Village) : News;

/// <summary>A campaign has set up camp outside a foreign village.</summary>
/// <param name="IsGarrison">It is now stationed with a vassal.</param>
public sealed record CampaignArrived(string Village, bool IsGarrison = false) : News;

/// <summary>A campaign heads home on its own.</summary>
public sealed record CampaignTurnsBack(string Village, TurnBackReason Reason) : News;

public sealed record CampaignReturned(string Village, int People) : News;

/// <summary>Nobody from the campaign is alive.</summary>
public sealed record CampaignLost(string Village) : News;

/// <summary>A village takes up arms because you are attacking it.</summary>
public sealed record VillageAttacked(string Village, int Defenders) : News;

/// <summary>A village surrenders and awaits your decision.</summary>
public sealed record VillageDefeated(string Village) : News;

/// <param name="Captured">Number of your wounded now held by the village.</param>
public sealed record VillageHeldOut(string Village, int Captured) : News;

public sealed record VillagePlundered(string Village, IReadOnlyList<Goods> Loot) : News;

public sealed record VillageSpared(string Village) : News;

/// <summary>A defeated village is now your vassal.</summary>
public sealed record VillageSubjugated(string Village) : News;

/// <summary>A village has submitted to you voluntarily.</summary>
public sealed record VillageJoined(string Village) : News;

/// <summary>With the first vassal your village becomes a capital and gets a name.</summary>
public sealed record RealmFounded(string Name) : News;

/// <param name="Villages">All vassals that paid today.</param>
public sealed record TributeReceived(IReadOnlyList<string> Villages, IReadOnlyList<Goods> Goods) : News;

/// <param name="Villages">Vassals with so little loyalty that they give nothing today.</param>
public sealed record TributeRefused(IReadOnlyList<string> Villages) : News;

/// <summary>The loyalty of a vassal has dropped below a threshold.</summary>
public sealed record VassalUnrest(string Village, Unrest Unrest) : News;

/// <summary>A vassal attacks your stationed squads.</summary>
public sealed record RevoltStarted(string Village, int Rebels) : News;

/// <summary>The revolt is put down, the village remains your vassal.</summary>
public sealed record RevoltCrushed(string Village) : News;

/// <summary>A vassal has risen up and is free again.</summary>
/// <param name="Captured">Number of your wounded it now holds.</param>
public sealed record VassalFreed(string Village, int Captured) : News;

/// <summary>People of a vassal begin their service with you.</summary>
public sealed record LevyArrived(string Village, int Count) : News;

public sealed record LevyWentHome(string Village, int Count) : News;

/// <summary>One of them will never come home.</summary>
public sealed record LevyFallen(string Name, string Village) : News;

/// <summary>Their village is abandoned, so they stay with you.</summary>
public sealed record LevyStayed(string Village, int Count) : News;

/// <summary>A neighbouring village has subjugated another one and now rules a kingdom.</summary>
public sealed record KingdomFounded(string Kingdom, string Village) : News;

public sealed record KingdomTookVillage(string Kingdom, string Village) : News;

/// <summary>A village has repelled the attack of another one.</summary>
public sealed record VillageResisted(string Attacker, string Village) : News;

public sealed record KingdomCrushedRevolt(string Kingdom, string Village) : News;

/// <summary>A vassal of a foreign kingdom has freed itself.</summary>
public sealed record KingdomLostVillage(string Kingdom, string Village) : News;

public sealed record KingdomFell(string Kingdom) : News;

/// <param name="Age">In years.</param>
/// <param name="IsChild">Whether the new ruler is the son or daughter of the old one.</param>
public sealed record RulerDied(string Kingdom, string Name, bool IsFemale, int Age, string Heir, bool IsHeirFemale, bool IsChild = false) : News;

/// <summary>After the death of their ruler these villages no longer belong to the kingdom.</summary>
public sealed record VassalsLeft(string Kingdom, IReadOnlyList<string> Villages) : News;

/// <summary>Two foreign kingdoms are at war from now on.</summary>
public sealed record WarDeclared(string Kingdom, string Enemy) : News;

/// <param name="IsBound">The village now belongs to the victor. Otherwise the victor has enough vassals, and it is free.</param>
public sealed record WarVillageTaken(string Kingdom, string Village, string Enemy, bool IsBound) : News;

/// <summary>The capital has fallen, which is the end of its kingdom.</summary>
public sealed record WarCapitalTaken(string Kingdom, string Capital, bool IsBound) : News;

public sealed record WarAttackRepelled(string Kingdom, string Village) : News;

/// <param name="IsClear">The loser has to pay gold.</param>
public sealed record WarEnded(string Winner, string Loser, bool IsClear) : News;

/// <summary>An envoy of a foreign kingdom stands by the fire and states a demand.</summary>
public sealed record EnvoyArrived(string Kingdom) : News;

/// <summary>After a refusal an army gathers against your village.</summary>
/// <param name="Days">Days until arrival.</param>
public sealed record InvasionAnnounced(string Kingdom, int Size, int Days) : News;

public sealed record InvasionStarted(string Kingdom, int Size, int Days) : News;

/// <summary>The kingdom has run out of people in the meantime.</summary>
public sealed record InvasionCalledOff(string Kingdom) : News;

/// <summary>The army is now attacking your village.</summary>
public sealed record InvasionArrived(string Kingdom, int Count) : News;

/// <param name="Captives">Wounded enemies who are now your captives.</param>
public sealed record InvasionRepelled(string Kingdom, int Captives) : News;

/// <summary>Your village has lost against an army.</summary>
public sealed record VillageSacked(string Kingdom, IReadOnlyList<Goods> Lost) : News;

/// <summary>Your village now belongs to a foreign kingdom.</summary>
public sealed record BecameVassal(string Kingdom, TributeLevel Tribute) : News;

public sealed record TributePaid(string Kingdom, IReadOnlyList<Goods> Goods) : News;

/// <summary>After a quiet year your lord demands less.</summary>
public sealed record TributeEased(string Kingdom, TributeLevel Tribute) : News;

/// <summary>Your lord sends fighters because bandits are threatening.</summary>
public sealed record GuardsArrived(string Kingdom, int Count) : News;

public sealed record RoseAgainstLord(string Kingdom) : News;

public sealed record BecameFree(string Kingdom, FreedomReason Reason) : News;

/// <summary>An army marches against one of your vassals.</summary>
public sealed record VassalThreatened(string Kingdom, string Village, int Days) : News;

/// <param name="HadHelp">Your squads stationed there joined the fight.</param>
public sealed record VassalDefended(string Kingdom, string Village, bool HadHelp) : News;

public sealed record VassalTaken(string Kingdom, string Village) : News;

/// <summary>The village or kingdom is your ally now.</summary>
public sealed record AllianceMade(string Village) : News;

public sealed record AllianceEnded(string Village, AllianceEnd Reason) : News;

/// <summary>A messenger stands by the fire and offers an alliance.</summary>
public sealed record AllianceOffered(string Village) : News;

/// <summary>A messenger from an ally stands by the fire and asks for help.</summary>
/// <param name="Days">Days until the attack.</param>
public sealed record HelpRequested(string Village, int Days) : News;

public sealed record HelpRefused(string Village) : News;

/// <summary>An ally you promised to help is no longer under threat.</summary>
public sealed record DangerPassed(string Village) : News;

/// <summary>Your squads stood by an ally.</summary>
public sealed record AllyHelped(string Village) : News;

/// <summary>You promised help and nobody was there.</summary>
/// <param name="WasLate">Your squads were still on the way.</param>
public sealed record AllyLetDown(string Village, bool WasLate) : News;

/// <summary>Allies send fighters because your village is threatened.</summary>
public sealed record AlliesArrived(string Village, int Count) : News;

/// <summary>An army marches against one of your allies.</summary>
public sealed record AllyThreatened(string Kingdom, string Village, int Days) : News;

/// <param name="HadHelp">Your squads joined the fight.</param>
public sealed record AllyDefended(string Kingdom, string Village, bool HadHelp) : News;

/// <summary>Two foreign kingdoms stand together against you.</summary>
public sealed record KingdomsAllied(string First, string Second) : News;

public sealed record KingdomsParted(string First, string Second) : News;

public sealed record LootBrought(string Village, IReadOnlyList<Goods> Loot) : News;

public sealed record CaptivesTaken(string Village, int Count) : News;

/// <summary>After a victory your people are freed from captivity.</summary>
public sealed record CaptivesFreed(string Village, int Count) : News;

/// <summary>A captive was allowed to leave when the time limit ran out.</summary>
public sealed record CaptiveWentHome(string Name, string Village) : News;

public sealed record CaptiveEscaped(string Name, string Village) : News;

/// <summary>Nobody paid the ransom, so they stay in the foreign village forever.</summary>
public sealed record CaptiveStayed(string Name, string Village) : News;

public sealed record PromiseEnded(string Name, Wish Wish, bool WasKept) : News;

/// <summary>The appointed successor now leads the village.</summary>
/// <param name="IsFamily">Whether the new leader belongs to the family of the old one.</param>
public sealed record LeaderSucceeded(string Name, bool IsFamily = false) : News;

/// <param name="IsLeaderWedding">Whether the leader is one of the two.</param>
public sealed record CoupleMarried(string Name, string Partner, bool IsLeaderWedding) : News;

public sealed record ChildBorn(string Name, bool IsFemale, string Mother, string Father) : News;

/// <summary>Is an adult from now on and can work.</summary>
public sealed record ChildGrewUp(string Name, bool IsFemale) : News;

public sealed record WinterIsNear(int Days, int DaysOfCoal) : News;

/// <param name="Year">Year in which the winter began.</param>
public sealed record WinterSurvived(long Year) : News;
