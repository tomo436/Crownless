using Crownless.Simulation.Combat;
using Crownless.Simulation.Disasters;
using Crownless.Simulation.Economy;
using Crownless.Simulation.Neighbors;
using Crownless.Simulation.People;
using Crownless.Simulation.Realms;
using Crownless.Simulation.Recruiting;
using Crownless.Simulation.Time;
using Crownless.Simulation.Trade;
using Crownless.Simulation.Victory;
using Crownless.Simulation.World;

namespace Crownless.Simulation;

/// <summary>
/// The entire state of a game. Everything stored here belongs in the save game.
/// The player intervenes only through the public methods.
/// </summary>
public sealed class GameState
{
    internal const float StartingReputation = 50f;
    internal const ulong FateSeed = 0x5DEECE66DF0F0F0Ful;
    private const float MaxReputation = 100f;
    private const float ReputationPerGoodDay = 0.3f;
    private const float ReputationPerStarved = -8f;
    private const float WellFed = 20f;
    private const float GriefPerDeath = 20f;

    /// <summary>From this contentment on someone would marry the leader.</summary>
    public const float WillingContentment = 55f;

    /// <summary>In larger villages not everyone knows everyone, so a death affects each individual less.</summary>
    private const float CloseCommunity = 10f;
    private const int DaysOfWinterWarning = 3;
    private const int TicksBetweenAssignments = 10;
    private const int MaxBlows = 100;
    private const int TicksBetweenSaplings = 2;
    private const int TilesPerSapling = 256 * 256;

    /// <summary>Where this many of the eight neighbouring tiles carry trees, no more grow back. Otherwise every forest would become impenetrable over the years.</summary>
    private const int DenseForest = 5;

    private readonly List<Resident> _residents = [];
    private readonly bool[] _mainland;
    private readonly List<Stranger> _strangers = [];
    private readonly List<Animal> _animals = [];
    private readonly List<Bandit> _bandits = [];
    private readonly List<Defender> _defenders = [];
    private readonly List<Captive> _captives = [];
    private readonly List<Squad> _squads = [];
    private readonly List<Neighbor> _neighbors = [];
    private readonly List<Caravan> _caravans = [];
    private readonly List<Campaign> _campaigns = [];
    private readonly List<Kingdom> _kingdoms = [];
    private readonly List<War> _wars = [];
    private readonly List<Settlers> _settlers = [];
    private List<News> _news = [];
    private List<Blow> _blows = [];

    internal GameState(WorldMap map, GameDate date, GameRandom random, GameRandom? fate = null)
    {
        Fate = fate ?? new GameRandom(random.State ^ FateSeed);
        Map = map;
        Climate = map.GetBiome(map.Start);
        Date = date;
        Random = random;
        Pathfinder = new Pathfinder(map);
        Wildlife = new Wildlife(map);
        _mainland = map.FindConnected(map.Start, t => !map.GetTerrain(t.X, t.Y).IsBarrier());
    }

    public WorldMap Map { get; }
    public GameDate Date { get; private set; }
    public Stock Stock { get; } = new();
    internal Wildlife Wildlife { get; }
    public IReadOnlyList<Resident> Residents => _residents;
    /// <summary>Residents without the people vassals have sent as tribute.</summary>
    public int Villagers => _residents.Count(r => !r.IsLevy);

    public Resident? Leader => _residents.Find(r => r.IsLeader);

    /// <summary>Takes over when the leader dies: whoever was appointed, otherwise the eldest grown child or the spouse.</summary>
    public Resident? Successor => _residents.Find(r => r.Id == SuccessorId && !r.IsLeader) ?? (Leader is { } leader ? FamilyBehavior.FindHeir(this, leader) : null);

    /// <summary>Whether the successor descends from the ruling family or is married to the leader.</summary>
    public bool IsDynastySafe => Leader is { } leader && Successor is { } next && FamilyBehavior.ContinuesFamily(leader, next);

    /// <summary>Whether the player has chosen the successor.</summary>
    public bool IsSuccessorAppointed => _residents.Exists(r => r.Id == SuccessorId && !r.IsLeader);

    public Resident? FindSpouse(Resident resident) => FamilyBehavior.FindSpouse(this, resident);

    public IEnumerable<Resident> GetChildren(Resident parent) => FamilyBehavior.ChildrenOf(this, parent);

    /// <summary>Whether the leader can marry this person right now.</summary>
    public MarriageProblem CheckMarriage(Resident partner) => FamilyBehavior.CheckMarriage(this, partner);

    /// <summary>The leader marries. The village eats and celebrates.</summary>
    public bool TryMarry(Resident partner) => FamilyBehavior.TryMarry(this, partner);

    /// <summary>Meals the leader's wedding costs.</summary>
    public const int FeastMeals = FamilyBehavior.FeastMeals;

    /// <summary>Without a leader the game is lost.</summary>
    public bool IsLost => Leader is null;

    public Chronicle Chronicle { get; } = new();

    /// <summary>New years in a row on which no other village was as wealthy as yours.</summary>
    internal int RichYears { get; set; }

    /// <summary>How far you are from each goal.</summary>
    public VictoryProgress GetProgress() => VictoryBehavior.GetProgress(this);

    /// <summary>What it takes to reach the goals.</summary>
    public const int VassalsForKingdom = VictoryBehavior.VassalsForKingdom, YearsForRichest = VictoryBehavior.YearsForRichest, WealthForRichest = VictoryBehavior.MinWealth;

    /// <summary>Strangers nearby who do not belong to the village yet.</summary>
    public IReadOnlyList<Stranger> Strangers => _strangers;

    /// <summary>All people on the map.</summary>
    public IEnumerable<Resident> People => _residents.Concat(_strangers.Select(s => s.Person)).Concat(Merchant is { } merchant ? [merchant.Person] : []).Concat(Envoy is { } envoy ? [envoy.Person] : []).Concat(Messenger is { } messenger ? [messenger.Person] : []).Concat(_captives.Select(c => c.Person));

    /// <summary>Wolves and bears on the map.</summary>
    public IReadOnlyList<Animal> Animals => _animals;

    public IReadOnlyList<Bandit> Bandits => _bandits;

    /// <summary>Residents of foreign villages who are fighting against you right now.</summary>
    public IReadOnlyList<Defender> Defenders => _defenders;

    /// <summary>Captives held by us and our people in foreign villages.</summary>
    public IReadOnlyList<Captive> Captives => _captives;

    /// <summary>All animals, bandits and defenders.</summary>
    public IEnumerable<Enemy> Enemies => _animals.Concat<Enemy>(_bandits).Concat(_defenders);

    /// <summary>The bandit camp or null. Bandits appear only from the second year on.</summary>
    public BanditCamp? Camp { get; internal set; }

    /// <summary>Number of ordinary strangers who still stay away because refugees came in their place.</summary>
    internal int ArrivalsReplaced { get; set; }

    /// <summary>Foreign villages, including the abandoned ones.</summary>
    public IReadOnlyList<Neighbor> Neighbors => _neighbors;

    /// <summary>Groups on the way to found or resettle a village.</summary>
    public IReadOnlyList<Settlers> Settlers => _settlers;

    /// <summary>Everyone walking across the map in a column: armies of foreign kingdoms and settlers.</summary>
    public IEnumerable<Column> Columns => _kingdoms.Select(k => k.March).Where(m => m is { HasStarted: true }).Concat<Column?>(_settlers)!;

    /// <summary>Your realm, or null as long as you have never had a vassal.</summary>
    public Realm? Realm { get; internal set; }

    /// <summary>Villages that pay you tribute.</summary>
    public IEnumerable<Neighbor> Vassals => _neighbors.Where(n => n.Vassalage is not null);

    /// <summary>Villages and capitals of kingdoms that are allied with you.</summary>
    public IEnumerable<Neighbor> Allies => _neighbors.Where(n => n.Alliance is not null);

    /// <summary>An ally asking for your help, or null.</summary>
    public Plea? Plea { get; internal set; }

    /// <summary>Messenger of an ally or of a village that wants to be one, or null.</summary>
    public Messenger? Messenger { get; internal set; }

    /// <summary>Whether the two foreign kingdoms stand together against you.</summary>
    public bool HasPact { get; internal set; }

    /// <summary>Kingdoms founded by neighbouring villages.</summary>
    public IReadOnlyList<Kingdom> Kingdoms => _kingdoms;

    /// <summary>Wars the foreign kingdoms wage against each other.</summary>
    public IReadOnlyList<War> Wars => _wars;

    /// <summary>Envoy of a foreign kingdom who is on the way or waiting for your answer, or null.</summary>
    public Envoy? Envoy { get; internal set; }

    /// <summary>Army that is gathering against your village, on the march or returning home, or null.</summary>
    public Invasion? Invasion { get; internal set; }

    /// <summary>Your lord, or null while your village is free.</summary>
    public Lord? Lord { get; internal set; }

    /// <summary>Before this no village attacks another one, including yours.</summary>
    internal long TruceTick { get; set; } = KingdomBehavior.TruceTicks;

    /// <summary>Before this no further foreign kingdom emerges.</summary>
    internal long NextFoundingTick { get; set; }

    /// <summary>All caravans that are gathering or on the road.</summary>
    public IReadOnlyList<Caravan> Caravans => _caravans;

    /// <summary>All campaigns that are gathering or on the road.</summary>
    public IReadOnlyList<Campaign> Campaigns => _campaigns;

    /// <summary>The travelling merchant who is here or on the way, or null.</summary>
    public Merchant? Merchant { get; internal set; }

    /// <summary>Whether professional soldiers are paid gold every day while there is any.</summary>
    public bool PaysSoldiers { get; set; } = true;

    public IReadOnlyList<Squad> Squads => _squads;

    public IReadOnlyList<Promise> Promises => OpenPromises;

    /// <summary>What people say about the village, from 0 (bad) to 100 (good).</summary>
    public float Reputation { get; internal set; } = StartingReputation;

    /// <summary>The stranger the leader is walking to or talking to.</summary>
    public Stranger? TalkPartner => Leader is { Activity: Activity.GoingToTalk or Activity.Talking }
        ? _strangers.Find(s => s.Id == TalkPartnerId)
        : null;

    public bool IsTalking => Leader?.Activity == Activity.Talking && TalkPartner is not null;

    /// <summary>The fire needs coal only in winter, and none at all in the desert.</summary>
    public bool FireBurns => Date.Season != Season.Winter || FuelTicks > 0 || !World.Climate.NeedsWinterFire(Climate);

    /// <summary>Biome the village stands in.</summary>
    public Biome Climate { get; }

    /// <summary>Whether epidemics, fires, droughts and storms can happen in this game.</summary>
    public bool HasDisasters { get; internal set; } = true;

    /// <summary>Whether someone in the village is or was ill since the last outbreak.</summary>
    public bool IsEpidemic { get; internal set; }

    /// <summary>People the current or last epidemic has cost.</summary>
    internal int EpidemicDeaths { get; set; }

    /// <summary>Start of the last or next snowstorm, 0 before the first one.</summary>
    internal long StormTick { get; set; }

    public bool IsStorm => StormTick != 0 && Date.Tick >= StormTick && Date.Tick < StormTick + WeatherBehavior.StormTicks;

    /// <summary>Last year whose summer was too dry, 0 if none was.</summary>
    internal long DroughtYear { get; set; }

    public bool IsDrought => DroughtYear == Date.Year && Date.Season == Season.Summer;

    /// <summary>Whether a finished well waters the fields of this farm.</summary>
    public bool IsWatered(Structure farm) => FireBehavior.HasWell(this, farm.Position, WeatherBehavior.WellRange);

    /// <summary>Grain each field of this farm yields this year.</summary>
    public int GetGrainPerField(Structure farm) => Work.GetGrainPerField(this, farm);

    /// <summary>Number of housing places in finished buildings.</summary>
    public int Housing => Map.Structures.Where(s => s.IsBuilt).Sum(s => s.Info.Housing);

    /// <summary>Share of the residents who find a seat in a chapel, from 0 to 1. They are more content.</summary>
    public float Solace => Math.Min(1, Map.Structures.Count(s => s is { Kind: StructureKind.Chapel, IsBuilt: true }) * Needs.SeatsPerChapel / (float)Math.Max(1, _residents.Count));

    /// <summary>So many residents find a seat in one chapel.</summary>
    public const int SeatsPerChapel = Needs.SeatsPerChapel;

    /// <summary>Range of a watchtower in tiles.</summary>
    public const int WatchtowerRange = WatchtowerBehavior.Range;

    internal GameRandom Random { get; }

    /// <summary>Separate random numbers for families, illness and disasters.</summary>
    internal GameRandom Fate { get; }
    internal Pathfinder Pathfinder { get; }
    internal List<Promise> OpenPromises { get; } = [];
    internal int SuccessorId { get; set; }
    internal int TalkPartnerId { get; set; }
    internal int FuelTicks { get; set; }
    internal int NextResidentId { get; set; } = 1;
    internal int NextStructureId { get; set; } = 1;
    /// <summary>Animals, bandits and defenders share these numbers.</summary>
    internal int NextAnimalId { get; set; } = 1;

    /// <summary>Before this bandits do not pitch a new camp.</summary>
    internal long NextCampTick { get; set; }

    /// <summary>Before this no merchant comes.</summary>
    internal long NextMerchantTick { get; set; }

    /// <summary>Number of meals the opened salt still seasons.</summary>
    internal int SaltedMeals { get; set; }

    /// <param name="home">Biome the village is founded in.</param>
    public static GameState NewGame(int seed, Biome home = Biome.Grassland, bool hasDisasters = true) => NewGame(WorldGenerator.Generate(seed, home: home), hasDisasters);

    internal static GameState NewGame(WorldMap map, bool hasDisasters = true)
    {
        var game = new GameState(map, default, new GameRandom((ulong)(uint)map.Seed)) { NextMerchantTick = MerchantBehavior.FirstArrivalTick, HasDisasters = hasDisasters };
        StartingVillage.Found(game);
        game.Chronicle.Add(new Reign(game.Leader!.Name, game.Leader.IsFemale, 0, IsFamily: true));
        NeighborPlacer.Place(game);
        return game;
    }

    public PlacementResult CheckPlacement(StructureKind kind, TilePos position) => Construction.Check(this, kind, position);

    /// <summary>Pays for the material and creates a construction site.</summary>
    public PlacementResult TryBuild(StructureKind kind, TilePos position) => Construction.TryBuild(this, kind, position);

    public bool CanDemolish(Structure structure) => Construction.CanDemolish(this, structure);

    public (int Wood, int Stone) GetRefund(Structure structure) => Construction.GetRefund(structure);

    public bool TryDemolish(Structure structure) => Construction.TryDemolish(this, structure);

    public void SetPriority(Structure structure, WorkPriority priority)
    {
        structure.Priority = priority;
        JobAssignment.Update(this);
    }

    /// <summary>Chooses what a smithy produces.</summary>
    public void SetProduct(Structure structure, Resource product)
    {
        if (!Recipe.ProductsOf(structure.Kind).Contains(product)) throw new ArgumentException("Nobody here can produce that.", nameof(product));
        structure.Product = product;
        JobAssignment.Update(this);
    }

    public SmithyProblem GetSmithyProblem(Structure smithy) => Work.GetSmithyProblem(this, smithy);

    /// <summary>Trees a woodcutter can reach from here.</summary>
    public int CountTrees(Structure hut) => Work.CountTrees(this, hut);

    /// <summary>How much game lives within range of a hunter's lodge, from 0 to 1, and how many people the area feeds in the long run.</summary>
    public (float Share, int Feeds) GetWildlife(Structure lodge) => Work.GetWildlife(this, lodge);

    public void NameSuccessor(Resident resident)
    {
        if (resident.IsLeader || resident.IsLevy || resident.IsChild || !_residents.Contains(resident)) throw new ArgumentException("Only grown residents can become successor.", nameof(resident));
        SuccessorId = resident.Id;
    }

    /// <summary>Sends the leader to a tile.</summary>
    public OrderResult SendLeader(TilePos tile) => LeaderOrders.GoTo(this, tile);

    /// <summary>Duration of the journey from the village, rounded up to whole days.</summary>
    public int GetTravelDays(Neighbor neighbor) => NeighborBehavior.GetTravelDays(this, neighbor);

    /// <summary>Sends the leader to a neighbouring village to learn about supplies and prices.</summary>
    public OrderResult Visit(Neighbor neighbor) => LeaderOrders.Visit(this, neighbor);

    /// <summary>How a village sets its prices for you, from 0 to 100: half by reputation, half by relationship.</summary>
    public float GetStanding(Neighbor neighbor) => (Reputation + neighbor.Relation) / 2;

    public CaravanProblem CheckCaravan(Structure post, CaravanPlan plan) => CaravanBehavior.Check(this, post, plan);

    /// <summary>Takes goods, gold and provisions from storage and calls the carriers to the trading post.</summary>
    public CaravanProblem SendCaravan(Structure post, CaravanPlan plan) => CaravanBehavior.Send(this, post, plan);

    /// <summary>Only possible while the caravan is still gathering.</summary>
    public bool TryCancel(Caravan caravan) => CaravanBehavior.TryCancel(this, caravan);

    public IEnumerable<Resident> GetMembers(Caravan caravan) => CaravanBehavior.MembersOf(this, caravan);

    /// <summary>Meals a caravan takes along for the journey.</summary>
    /// <param name="people">Carriers and escorts.</param>
    public int CountProvisions(Neighbor neighbor, int people) => CaravanBehavior.CountProvisions(this, neighbor, people);

    /// <summary>Carriers and escorts of this order.</summary>
    public int CountPeople(CaravanPlan plan) => CaravanBehavior.CountPeople(this, plan);

    /// <summary>Whether these squads can march against a village right now.</summary>
    public CampaignProblem CheckCampaign(Neighbor neighbor, IReadOnlyCollection<int> squadIds) => CampaignBehavior.Check(this, neighbor, squadIds);

    /// <summary>Takes provisions from storage and calls the squads there.</summary>
    public CampaignProblem SendCampaign(Neighbor neighbor, IReadOnlyCollection<int> squadIds) => CampaignBehavior.Send(this, neighbor, squadIds);

    /// <summary>Cancels a campaign that is still gathering and calls any other one home.</summary>
    public bool TryEnd(Campaign campaign) => CampaignBehavior.TryEnd(this, campaign);

    /// <summary>How much reputation drops by attacking a village, and once more by plundering or subjugating it.</summary>
    public const float AttackReputation = BattleBehavior.AttackReputation, PlunderReputation = BattleBehavior.PlunderReputation, SubjugateReputation = BattleBehavior.SubjugateReputation;

    /// <summary>All squads of the campaign attack the village they are camped at. Reputation and relationships suffer immediately.</summary>
    public OrderResult AttackVillage(Campaign campaign) => BattleBehavior.Attack(this, campaign);

    /// <summary>What the campaign would take when plundering the defeated village.</summary>
    public IReadOnlyList<Goods> GetLoot(Campaign campaign) => BattleBehavior.GetLoot(this, campaign);

    /// <summary>Wounded enemies the campaign could take along after the victory.</summary>
    public int CountPossibleCaptives(Campaign campaign) => BattleBehavior.CountPossibleCaptives(this, campaign);

    /// <summary>Decides the fate of the village after the victory. The campaign then returns home.</summary>
    /// <param name="takesCaptives">Ignored if the village becomes your vassal.</param>
    /// <returns>False if there is nothing to decide here.</returns>
    public bool TrySettle(Campaign campaign, Settlement settlement, bool takesCaptives) => BattleBehavior.TrySettle(this, campaign, settlement, takesCaptives);

    /// <summary>How likely a village is to become your vassal voluntarily, and why.</summary>
    public Consent GetConsent(Neighbor neighbor) => RealmBehavior.GetConsent(this, neighbor);

    /// <summary>How long a village refuses to talk about submission after turning you down.</summary>
    public const int DaysBetweenTalks = RealmBehavior.DaysBetweenTalks;

    /// <summary>Whether the leader can negotiate about it in this village right now.</summary>
    public NegotiationProblem CheckNegotiation(Neighbor neighbor) => RealmBehavior.CheckNegotiation(this, neighbor);

    /// <summary>Asks the village the leader is standing in to submit to you.</summary>
    /// <returns>True if it is now your vassal.</returns>
    public bool TryNegotiate(Neighbor neighbor) => RealmBehavior.TryNegotiate(this, neighbor);

    /// <summary>How likely a village is to enter into an alliance with you, and why.</summary>
    public AllianceInterest GetInterest(Neighbor neighbor) => AllianceBehavior.GetInterest(this, neighbor);

    /// <summary>Whether the leader can negotiate an alliance in this village right now.</summary>
    public AllianceProblem CheckAlliance(Neighbor neighbor) => AllianceBehavior.Check(this, neighbor);

    /// <summary>Offers an alliance to the village the leader is standing in.</summary>
    /// <returns>True if it is now your ally.</returns>
    public bool TryAlly(Neighbor neighbor) => AllianceBehavior.TryNegotiate(this, neighbor);

    /// <summary>How much reputation drops when you break an alliance.</summary>
    public const float BrokenAllianceReputation = AllianceBehavior.BrokenReputation;

    public bool TryBreakAlliance(Neighbor ally) => AllianceBehavior.TryBreak(this, ally);

    /// <summary>Accepts or refuses what the messenger by the fire asks for.</summary>
    public bool TryAnswerMessenger(bool isYes) => PleaBehavior.TryAnswer(this, isYes);

    /// <summary>Estimated days until the ally is attacked.</summary>
    public int GetDaysLeft(Plea plea) => PleaBehavior.GetDaysLeft(this, plea);

    /// <summary>How much a vassal pays from the next time on.</summary>
    public void SetTribute(Neighbor vassal, TributeLevel gold, TributeLevel goods, TributeLevel troops = TributeLevel.None)
    {
        if (!Enum.IsDefined(gold) || !Enum.IsDefined(goods) || !Enum.IsDefined(troops)) throw new ArgumentException("There is no such tribute.");
        if (vassal.Vassalage is not { } bond) return;
        bond.Gold = gold;
        bond.Goods = goods;
        bond.Troops = troops;
    }

    /// <summary>Number of a vassal's people who serve you after the next payment.</summary>
    public int GetLevySize(Neighbor vassal) => LevyBehavior.GetSize(this, vassal);

    /// <summary>People of this vassal currently serving you.</summary>
    public IEnumerable<Resident> GetLevies(Neighbor vassal) => LevyBehavior.LeviesOf(this, vassal);

    /// <summary>How likely a vassal is to rise up on any one day, in percent.</summary>
    public int GetRevoltChance(Neighbor vassal) => RevoltBehavior.GetChance(this, vassal);

    /// <summary>Healthy people you have stationed with this vassal or ally.</summary>
    public IEnumerable<Resident> GetGuards(Neighbor village) => RevoltBehavior.GuardsOf(this, village);

    /// <summary>Whether this campaign is stationed with a vassal, or with an ally who needs help.</summary>
    public bool IsGarrison(Campaign campaign) => CampaignBehavior.IsGarrison(this, campaign);

    /// <summary>What a vassal would pay with today's supplies.</summary>
    public IReadOnlyList<Goods> GetTribute(Neighbor vassal) => RealmBehavior.GetTribute(vassal);

    public int DaysUntilTribute => RealmBehavior.DaysUntilTribute(Date);

    /// <summary>How the loyalty of a vassal changes within a year if everything stays as it is.</summary>
    public float GetLoyaltyPerYear(Neighbor vassal) => RealmBehavior.GetLoyaltyPerYear(vassal);

    /// <summary>The kingdom whose capital this village is, or null.</summary>
    public Kingdom? FindKingdom(int capitalId) => _kingdoms.Find(k => k.CapitalId == capitalId);

    /// <summary>The foreign kingdom a village belongs to, as capital or vassal, or null.</summary>
    public Kingdom? KingdomOf(Neighbor neighbor) => FindKingdom(neighbor.Fealty?.LordId ?? neighbor.Id);

    public IEnumerable<Neighbor> VassalsOf(Kingdom kingdom) => _neighbors.Where(n => n.Fealty?.LordId == kingdom.CapitalId);

    /// <summary>The war this kingdom is waging, or null.</summary>
    public War? WarOf(Kingdom kingdom) => _wars.Find(w => w.SideOf(kingdom) is not null);

    /// <summary>The kingdom it is at war with, or null.</summary>
    public Kingdom? EnemyOf(Kingdom kingdom) => WarOf(kingdom) is { } war ? FindKingdom(war.OpponentOf(kingdom)) : null;

    /// <summary>Estimated days until an army reaches its destination, or its home on the way back.</summary>
    public int GetDaysLeft(March march) => MarchBehavior.GetDaysLeft(this, march);

    /// <summary>How long the front of an army takes for its current step, in ticks.</summary>
    public int GetStepDuration(Column column) => ColumnWalk.GetStepDuration(this, column);

    /// <summary>Estimated days until the settlers arrive.</summary>
    public int GetDaysLeft(Settlers settlers) => Math.Max(1, (ColumnWalk.GetTicksLeft(this, settlers) + GameDate.TicksPerDay - 1) / GameDate.TicksPerDay);

    /// <summary>Whether it makes sense to look for a place for a daughter village at all.</summary>
    public SettleProblem CheckNewVillage() => SettlerBehavior.CheckNew(this);

    /// <summary>Whether your settlers could found a village here. <paramref name="center"/> is the top left tile of its fire.</summary>
    public SettleProblem CheckSite(TilePos center) => SettlerBehavior.CheckSite(this, center);

    /// <summary>The plots on which a village at this place would build its houses.</summary>
    public IReadOnlyList<TilePos> FindPlots(TilePos center) => NeighborPlacer.FindPlots(this, center);

    /// <returns>Null if the place is unsuitable or there is no route.</returns>
    public SettlementPlan? PlanSettlement(TilePos center) => SettlerBehavior.PlanOwn(this, center);

    /// <returns>Null if someone lives there or there is no route.</returns>
    public SettlementPlan? PlanSettlement(Neighbor ruin) => SettlerBehavior.PlanOwn(this, ruin);

    /// <param name="count">From <see cref="Neighbors.Settlers.MinCount"/> to <see cref="Neighbors.Settlers.MaxCount"/>.</param>
    public SettleProblem CheckSettlers(SettlementPlan plan, int count) => SettlerBehavior.Check(this, plan, count);

    /// <summary>What the settlers would take with them.</summary>
    public IReadOnlyList<Goods> GetSettlerSupplies(SettlementPlan plan, int count) => SettlerBehavior.GetSupplies(this, plan, count);

    public SettleProblem SendSettlers(SettlementPlan plan, int count) => SettlerBehavior.Send(this, plan, count);

    /// <summary>All fighters a foreign kingdom currently has at home.</summary>
    public int CountFighters(Kingdom kingdom) => FindNeighbor(kingdom.CapitalId)!.Fighters + VassalsOf(kingdom).Sum(v => v.Fighters);

    /// <summary>Fighters of the army marching against you, including the wounded and fleeing.</summary>
    public IEnumerable<Defender> Invaders => InvasionBehavior.InvadersOf(this);

    /// <summary>Estimated days until the army reaches you. 0 if it is already here or none is coming.</summary>
    public int DaysUntilInvasion => InvasionBehavior.GetDaysLeft(this);

    /// <summary>Whether the storage holds everything the envoy wants for it.</summary>
    public bool CanAnswer(EnvoyAnswer answer) => Envoy is { IsWaiting: true } envoy
        && (answer is EnvoyAnswer.Refuse or EnvoyAnswer.Submit || EnvoyBehavior.CanGive(this, answer == EnvoyAnswer.Pay ? envoy.Demand : envoy.Gift));

    /// <summary>Answers the envoy waiting by the fire.</summary>
    /// <returns>False if there is no envoy or the goods are missing.</returns>
    public bool TryAnswer(EnvoyAnswer answer) => EnvoyBehavior.TryAnswer(this, answer);

    /// <summary>What your lord takes next with today's supplies.</summary>
    public IReadOnlyList<Goods> GetOwnTribute() => LordBehavior.GetTribute(this);

    /// <summary>Gold for which your lord lets your village go.</summary>
    public int FreedomPrice => LordBehavior.GetPrice(this);

    public FreedomProblem CheckFreedomRansom() => LordBehavior.CheckRansom(this);

    public FreedomProblem CheckRevolt() => LordBehavior.CheckRevolt(this);

    /// <summary>Buys your village's freedom from its lord, who then leaves you alone for a year.</summary>
    public bool TryBuyFreedom() => LordBehavior.TryRansom(this);

    /// <summary>Rises against your lord. An army then marches against you.</summary>
    public bool TryRevolt() => LordBehavior.TryRevolt(this);

    /// <summary>Number of fighters your lord sends in case of a revolt, or 0 if no army can be raised.</summary>
    public int GetPunishmentSize() => Lord is { } lord && FindKingdom(lord.KingdomId) is { } kingdom && !InvasionBehavior.IsTooWeak(this, kingdom) ? InvasionBehavior.GetArmySize(this, kingdom, isPunishment: true) : 0;

    /// <summary>Whether this squad was sent by your lord or an ally and is only here for as long as danger threatens. It does not leave your village.</summary>
    public bool IsGuest(Squad squad) => squad.IsLevy && FindNeighbor(squad.VassalId) is { Vassalage: null };

    /// <summary>Releases a vassal into freedom. Not possible during a revolt.</summary>
    public bool TryReleaseVassal(Neighbor vassal) => RealmBehavior.TryRelease(this, vassal);

    /// <summary>Gives your realm another name or colour.</summary>
    /// <returns>False if the name is empty or too long.</returns>
    public bool TryRenameRealm(string name, int color) => RealmBehavior.TryRename(this, name, color);

    /// <summary>Releases a captive held by us. Word gets around.</summary>
    public bool TryRelease(Captive captive) => CaptiveBehavior.TryRelease(this, captive);

    /// <summary>Ransom in gold: what we pay for our people, what we get for others. 0 if their village cannot pay.</summary>
    public int GetRansom(Captive captive) => CaptiveBehavior.GetRansom(this, captive);

    /// <summary>Buys the freedom of one of ours or returns a captive for gold.</summary>
    public bool TryRansom(Captive captive) => CaptiveBehavior.TryRansom(this, captive);

    /// <summary>Chance in percent that a captive wants to stay with us, or 0 if they no longer talk about it.</summary>
    public int GetChance(Captive captive) => CaptiveBehavior.GetChance(this, captive);

    /// <summary>Asks a captive to move to the village.</summary>
    public bool TryPersuade(Captive captive) => CaptiveBehavior.TryPersuade(this, captive);

    public IEnumerable<Resident> GetMembers(Campaign campaign) => CampaignBehavior.MembersOf(this, campaign);

    /// <summary>Meals these squads take along for the whole campaign.</summary>
    public int CountProvisions(Neighbor neighbor, IReadOnlyCollection<int> squadIds) => CampaignBehavior.CountProvisions(this, neighbor, CampaignBehavior.CountPeople(this, squadIds));

    public float GetDaysOfFood(Campaign campaign) => CampaignBehavior.GetDaysOfFood(this, campaign);

    /// <summary>How likely highwaymen are to ambush the caravan on the way there or back, in percent, and how many.</summary>
    public (int Percent, int Count) GetDanger(CaravanPlan plan)
    {
        int value = AmbushBehavior.GetValue(plan.Load) + plan.Gold;
        int chance = AmbushBehavior.GetChance(this, value, CountPeople(plan) - plan.Carriers);
        return (100 - (100 - chance) * (100 - chance) / 100, AmbushBehavior.GetSize(this, value));
    }

    /// <summary>What the trade would yield as of the last visit, or null if nobody has been there yet.</summary>
    public CaravanResult? EstimateCaravan(CaravanPlan plan)
    {
        if (FindNeighbor(plan.NeighborId) is not { LastVisit: { } visit } neighbor) return null;
        var cargo = new Stock();
        foreach (Goods goods in plan.Load.Append(new Goods(Resource.Gold, plan.Gold))) cargo.Add(goods);
        return CaravanTrade.Exchange(neighbor.AsLastSeen()!, plan, cargo, new GameDate(visit.Tick), GetStanding(neighbor));
    }

    /// <summary>Sends the leader to talk to a stranger.</summary>
    public OrderResult TalkTo(Stranger stranger) => LeaderOrders.TalkTo(this, stranger);

    /// <summary>Makes the leader attack an animal or bandit until it is dead or has fled.</summary>
    public OrderResult Attack(Enemy enemy) => LeaderOrders.Attack(this, enemy);

    /// <summary>Makes the leader attack a guard of the camp, or walk there if none is left.</summary>
    public OrderResult AttackCamp() => Leader is not { } leader ? OrderResult.NoLeader
        : Camp is not { } camp ? OrderResult.Unreachable
        : BanditBehavior.FindGuard(this, camp, leader.Tile) is { } guard ? Attack(guard) : SendLeader(camp.Door);

    /// <summary>Alarm: calls all healthy residents from work and puts them into squads by the fire.</summary>
    /// <returns>Number of newly called up residents.</returns>
    public int CallMilitia() => SquadBehavior.CallMilitia(this);

    /// <summary>Sends a militia squad back to work, and a vassal's people home.</summary>
    public void Dismiss(Squad squad) => SquadBehavior.Dismiss(this, squad);

    public RecruitProblem GetRecruitProblem(Structure barracks, SoldierKind kind) => Barracks.GetProblem(this, barracks, kind);

    /// <summary>Starts training a resident as a professional soldier. They receive a weapon from storage.</summary>
    public RecruitProblem Recruit(Structure barracks, SoldierKind kind) => Barracks.Recruit(this, barracks, kind);

    /// <summary>Discharges a soldier or recruit.</summary>
    /// <remarks>Anyone escorting a caravan or on a campaign stays in service until the return.</remarks>
    public void Discharge(Resident soldier)
    {
        if (soldier is { CaravanId: 0, CampaignId: 0 }) Barracks.Discharge(this, soldier);
    }

    public IEnumerable<Resident> GetSoldiers(Structure barracks) => Barracks.SoldiersOf(this, barracks);

    public IEnumerable<Resident> GetMembers(Squad squad) => SquadBehavior.MembersOf(this, squad);

    /// <summary>Whether the leader is close enough to encourage the squad.</summary>
    public bool IsLeaderNear(Squad squad) => SquadBehavior.IsLeaderNear(this, squad);

    /// <summary>Whether the squad takes no orders because it is away with a caravan or campaign.</summary>
    public bool IsOutOfReach(Squad squad) => SquadBehavior.IsOutOfReach(this, squad);

    public OrderResult Send(Squad squad, TilePos tile) => SquadBehavior.MoveTo(this, squad, tile);

    public OrderResult Attack(Squad squad, Enemy enemy) => SquadBehavior.Attack(this, squad, enemy);

    public OrderResult AttackCamp(Squad squad) => Camp is { } camp ? SquadBehavior.AttackCamp(this, squad, camp) : OrderResult.Unreachable;

    public OrderResult Hold(Squad squad) => SquadBehavior.Hold(this, squad);

    public void Retreat(Squad squad) => SquadBehavior.Retreat(this, squad);

    /// <summary>Bandits talk about a life in the village only from this reputation on.</summary>
    public const float BanditRecruitReputation = 60f;

    /// <summary>Whether the storage holds everything the bandits demand.</summary>
    public bool CanPayBandits => Camp is { IsDemanding: true } camp && camp.Demand.All(g => Stock[g.Resource] >= g.Amount);

    /// <summary>Gives the tribute to the messenger. The raid is called off.</summary>
    public bool TryPayBandits() => BanditBehavior.TryPay(this);

    /// <summary>Chance of success in percent of bringing the bandits to the village, or 0 if they do not talk about it.</summary>
    public int BanditRecruitChance => BanditBehavior.GetRecruitChance(this);

    /// <summary>Offers the bandits a new life in the village. If they refuse, they come sooner.</summary>
    public bool TryRecruitBandits() => BanditBehavior.TryRecruit(this);

    /// <summary>What the merchant currently asks for this good.</summary>
    public Deal GetPurchase(Merchant merchant, Resource resource) => MerchantBehavior.GetPurchase(this, merchant, resource);

    /// <summary>What the merchant currently pays for this good.</summary>
    public Deal GetSale(Merchant merchant, Resource resource) => MerchantBehavior.GetSale(this, merchant, resource);

    public bool TryBuy(Resource resource) => MerchantBehavior.TryBuy(this, resource);

    public bool TrySell(Resource resource) => MerchantBehavior.TrySell(this, resource);

    public int GetChance(Stranger stranger, Offer offer) => Persuasion.GetChance(this, stranger, offer);

    public bool IsWishMet(Stranger stranger) => Persuasion.IsWishMet(this, stranger);

    // Everything else is only possible during the conversation.

    public void AskForWish() => RequirePartner().IsWishKnown = true;

    public bool TryShareMeal() => Persuasion.TryShareMeal(this, RequirePartner());

    public OfferResult MakeOffer(Offer offer)
    {
        Stranger partner = RequirePartner();
        if (offer == Offer.Wish && !partner.IsWishKnown) throw new InvalidOperationException("The wish is not known yet.");
        return Persuasion.MakeOffer(this, partner, offer);
    }

    /// <summary>Breaks off the conversation or the way there.</summary>
    public void EndTalk()
    {
        // Anyone who agreed no longer counts as a stranger. That is why the activity decides and not the partner.
        if (Leader is { Activity: Activity.GoingToTalk or Activity.Talking } leader) ResidentBehavior.Stop(leader);
    }

    /// <summary>Advances the game by one tick.</summary>
    public void Advance()
    {
        Date = new GameDate(Date.Tick + 1);
        Pathfinder.StartTick();
        if (Date.Tick % GameDate.TicksPerSeason == 0) Farming.StartSeason(Map, Date.Season);
        if (Date.Season == Season.Winter) BurnFuel();
        if (Date.Tick % TicksBetweenSaplings == 0) GrowTrees();
        if (Date.Tick % TicksBetweenAssignments == 0) JobAssignment.Update(this);
        if (Date.Tick % TicksBetweenAssignments == 0) Barracks.Update(this);
        if (Date.Tick % TicksBetweenAssignments == 0) LevyBehavior.Update(this);
        if (Date.Tick % TicksBetweenAssignments == 0) Recruiting.Promises.Update(this);
        if (Date.Tick % TicksBetweenAssignments == 0) NeighborBehavior.UpdateVisit(this);
        if (Date.Tick % GameDate.TicksPerDay == 0) StartDay();
        foreach (Squad squad in _squads.ToArray()) SquadBehavior.Update(this, squad);
        CaravanBehavior.Update(this);
        BattleBehavior.Update(this);
        CampaignBehavior.Update(this);
        InvasionBehavior.Update(this);
        MarchBehavior.Update(this);
        SettlerBehavior.Update(this);
        CaptiveBehavior.Update(this);
        FireBehavior.Update(this);
        AdvanceResidents();
        // Backwards, because someone may leave the map in the process.
        for (int i = _strangers.Count - 1; i >= 0; i--) StrangerBehavior.Advance(this, _strangers[i]);
        MerchantBehavior.Advance(this);
        EnvoyBehavior.Advance(this);
        PleaBehavior.Advance(this);
        // Over a copy, because a whole pack may disappear in the process.
        foreach (Animal animal in _animals.ToArray())
        {
            if (_animals.Contains(animal)) AnimalBehavior.Advance(this, animal);
        }
        foreach (Bandit bandit in _bandits.ToArray())
        {
            if (_bandits.Contains(bandit)) BanditBehavior.Advance(this, bandit);
        }
        BanditBehavior.Update(this);
        WatchtowerBehavior.Update(this);
        foreach (Defender defender in _defenders.ToArray())
        {
            if (_defenders.Contains(defender)) BattleBehavior.Advance(this, defender);
        }
    }

    /// <summary>Returns all news since the last call.</summary>
    public IReadOnlyList<News> TakeNews()
    {
        List<News> news = _news;
        if (news.Count > 0) _news = [];
        return news;
    }

    /// <summary>Returns all blows and shots since the last call, only for display.</summary>
    public IReadOnlyList<Blow> TakeBlows()
    {
        List<Blow> blows = _blows;
        if (blows.Count > 0) _blows = [];
        return blows;
    }

    internal void AddBlow(TilePos from, TilePos to)
    {
        // Nobody may be watching.
        if (_blows.Count < MaxBlows) _blows.Add(new Blow(from, to));
    }

    internal void AddResident(Resident resident)
    {
        _residents.Add(resident);
        CountVillagers();
    }

    internal void CountVillagers() => Chronicle.MostResidents = Math.Max(Chronicle.MostResidents, Villagers);

    internal void RemoveResident(Resident resident) => _residents.Remove(resident);

    internal void AddStranger(Stranger stranger) => _strangers.Add(stranger);

    internal void RemoveStranger(Stranger stranger) => _strangers.Remove(stranger);

    internal void AddAnimal(Animal animal) => _animals.Add(animal);

    internal void RemoveAnimal(Animal animal) => _animals.Remove(animal);

    internal bool HasEnemies => _animals.Count + _bandits.Count + _defenders.Count > 0;

    /// <summary>Anyone lying on the ground or running home is no longer an enemy.</summary>
    internal Enemy? FindEnemy(int id) =>
        (Enemy?)_animals.Find(a => a.Id == id) ?? (Enemy?)_bandits.Find(b => b.Id == id) ?? _defenders.Find(d => d.Id == id && !d.IsLeaving);

    internal void AddDefender(Defender defender)
    {
        _defenders.Add(defender);
        if (defender.IsInvader) FindNeighbor(defender.NeighborId)!.AwayFighters++;
    }

    internal void RemoveDefender(Defender defender)
    {
        if (_defenders.Remove(defender) && defender.IsInvader) FindNeighbor(defender.NeighborId)!.AwayFighters--;
    }

    /// <summary>A kingdom without a ruler crowns one.</summary>
    internal void AddKingdom(Kingdom kingdom)
    {
        kingdom.Ruler ??= RulerBehavior.CreateFounder(this);
        _kingdoms.Add(kingdom);
    }

    internal void RemoveKingdom(Kingdom kingdom) => _kingdoms.Remove(kingdom);

    internal void AddSettlers(Settlers settlers) => _settlers.Add(settlers);

    internal void RemoveSettlers(Settlers settlers) => _settlers.Remove(settlers);

    internal void AddWar(War war) => _wars.Add(war);

    internal void RemoveWar(War war) => _wars.Remove(war);

    internal void AddCaptive(Captive captive) => _captives.Add(captive);

    internal void RemoveCaptive(Captive captive) => _captives.Remove(captive);

    internal void AddBandit(Bandit bandit) => _bandits.Add(bandit);

    internal void RemoveBandit(Bandit bandit) => _bandits.Remove(bandit);

    internal void AddSquad(Squad squad) => _squads.Add(squad);

    internal void RemoveSquad(Squad squad) => _squads.Remove(squad);

    internal Squad? FindSquad(int id) => _squads.Find(s => s.Id == id);

    internal void AddCaravan(Caravan caravan) => _caravans.Add(caravan);

    internal void RemoveCaravan(Caravan caravan) => _caravans.Remove(caravan);

    internal void AddCampaign(Campaign campaign) => _campaigns.Add(campaign);

    internal void RemoveCampaign(Campaign campaign) => _campaigns.Remove(campaign);

    public Campaign? FindCampaign(int id) => _campaigns.Find(c => c.Id == id);

    /// <param name="id">Number of the trading post it departs from.</param>
    public Caravan? FindCaravan(int id) => _caravans.Find(c => c.Id == id);

    public Neighbor? FindNeighbor(int id) => _neighbors.Find(n => n.Id == id);

    /// <summary>Puts the fire and houses on the map.</summary>
    internal void AddNeighbor(Neighbor neighbor)
    {
        _neighbors.Add(neighbor);
        foreach (TilePos building in neighbor.Houses.Prepend(neighbor.Center)) Map.SetOccupied(WorldMap.GetArea(building), true);
    }

    internal void AddNews(News news) => _news.Add(news);

    internal void ChangeReputation(float change) => Reputation = Math.Clamp(Reputation + change, 0f, MaxReputation);

    /// <summary>Reachable on foot from the start, ignoring buildings.</summary>
    internal bool IsOnMainland(TilePos tile) => _mainland[tile.Y * Map.Width + tile.X];

    private Stranger RequirePartner() =>
        IsTalking ? TalkPartner! : throw new InvalidOperationException("The leader is not talking to anyone right now.");

    private void StartDay()
    {
        Wildlife.StartDay();
        if (_residents.Count > 0 && _residents.All(r => r.Satiety > WellFed)) ChangeReputation(ReputationPerGoodDay);
        Barracks.PaySoldiers(this);
        StrangerBehavior.StartDay(this);
        MerchantBehavior.StartDay(this);
        NeighborBehavior.StartDay(this);
        SettlerBehavior.StartDay(this);
        RealmBehavior.StartDay(this);
        LordBehavior.StartDay(this);
        KingdomBehavior.StartDay(this);
        AllianceBehavior.StartDay(this);
        PleaBehavior.StartDay(this);
        if (IsLost) return;
        FamilyBehavior.StartDay(this);
        DiseaseBehavior.StartDay(this);
        FireBehavior.StartDay(this);
        WeatherBehavior.StartDay(this);
        VictoryBehavior.StartDay(this);
        AnimalBehavior.StartDay(this);
        BanditBehavior.StartDay(this);
        if (Date.Season == Season.Autumn) WarnOfWinter();
        if (Date.Season == Season.Spring && Date.DayOfSeason == 1) AddNews(new WinterSurvived(Date.Year - 1));
    }

    /// <summary>Always shortly before winter, at the start of autumn only if there is not enough coal yet.</summary>
    private void WarnOfWinter()
    {
        int days = GameDate.DaysPerSeason - Date.DayOfSeason + 1, coal = (int)Math.Min(GameDate.DaysPerYear, Provisions.DaysOfCoal(this));
        if (days == DaysOfWinterWarning || (days == GameDate.DaysPerSeason && coal < GameDate.DaysPerSeason)) AddNews(new WinterIsNear(days, coal));
    }

    private void AdvanceResidents()
    {
        int housing = Housing;
        var surroundings = new Surroundings(Date, Climate, IsStorm, IsThirsty: IsDrought && Climate == Biome.Desert && !Map.Structures.Any(s => s is { Kind: StructureKind.Well, IsBuilt: true }), Solace);
        List<Resident>? dead = null;
        int homes = 0;
        for (int i = 0; i < _residents.Count; i++)
        {
            Resident resident = _residents[i];
            // Only an attack can kill someone between two ticks.
            DeathCause? death = resident.Health <= 0
                ? resident.KilledBy ?? DeathCause.WildAnimal
                : Needs.Advance(resident, surroundings, ResidentBehavior.IsNearFire(this, resident), hasHome: resident.IsLevy || homes++ < housing);
            if (death is { } cause)
            {
                (dead ??= []).Add(resident);
                _news.Add(new ResidentDied(resident.Name, resident.IsFemale, resident.IsLeader, cause));
                if (cause == DeathCause.Hunger) ChangeReputation(ReputationPerStarved);
                if (cause == DeathCause.Disease) EpidemicDeaths++;
            }
            else ResidentBehavior.Advance(this, resident);
        }

        if (dead is null) return;
        Resident? leader = dead.Find(r => r.IsLeader), heir = leader is null ? null : FindLivingSuccessor(leader);
        foreach (Resident resident in dead)
        {
            SquadBehavior.Lose(this, resident);
            if (resident.IsLevy) LevyBehavior.Lose(this, resident);
        }
        _residents.RemoveAll(dead.Contains);
        Chronicle.Deaths += dead.Count;
        if (leader is not null)
        {
            SquadBehavior.LeaderDied(this);
            if (heir is not null) Succeed(leader!, heir);
        }
        float grief = GriefPerDeath * Math.Min(1, CloseCommunity / Math.Max(1, Villagers));
        foreach (Resident resident in _residents)
        {
            resident.Contentment = Needs.Clamp(resident.Contentment - grief * dead.Count(d => !d.IsLevy));
        }
        FamilyBehavior.Mourn(this, dead);
    }

    /// <summary>Leader and successor may die in the same moment.</summary>
    private Resident? FindLivingSuccessor(Resident leader) =>
        _residents.Find(r => r.Id == SuccessorId && !r.IsLeader && r.Health > 0) ?? (FamilyBehavior.FindHeir(this, leader) is { Health: > 0 } heir ? heir : null);

    private void Succeed(Resident old, Resident next)
    {
        next.IsLeader = true;
        FamilyBehavior.Crown(this, old, next);
        next.EmployerId = null;
        Barracks.Discharge(this, next);
        // Anyone already away leads the village only after returning.
        if (FindCaravan(next.CaravanId) is { State: CaravanState.Gathering }) CaravanBehavior.Leave(next);
        if (FindCampaign(next.CampaignId) is { State: CampaignState.Gathering }) CampaignBehavior.Leave(next);
        if (next.SquadId != 0) SquadBehavior.Remove(next);
    }

    private void BurnFuel()
    {
        if (!World.Climate.NeedsWinterFire(Climate)) return;
        if (FuelTicks > 0) FuelTicks = Math.Max(0, FuelTicks - (IsStorm ? WeatherBehavior.StormFuel : 1));
        if (FuelTicks == 0 && Stock.TryTake(new Goods(Resource.Coal, 1))) FuelTicks = Provisions.TicksPerCoal(this);
    }

    private int CountTreesAround(TilePos tile)
    {
        int trees = 0;
        for (int y = tile.Y - 1; y <= tile.Y + 1; y++)
        {
            for (int x = tile.X - 1; x <= tile.X + 1; x++)
            {
                if (new TilePos(x, y) != tile && Map.Contains(x, y) && Map.HasTree(x, y)) trees++;
            }
        }
        return trees;
    }

    /// <summary>Felled trees slowly grow back in the forest, equally fast on any map size.</summary>
    private void GrowTrees()
    {
        for (int i = 0; i < Math.Max(1, Map.Width * Map.Height / TilesPerSapling); i++) GrowTree();
    }

    private void GrowTree()
    {
        var tile = new TilePos(Random.Next(Map.Width), Random.Next(Map.Height));
        if (Map.GetTerrain(tile.X, tile.Y) == Terrain.ForestFloor && Map.IsWalkable(tile) && Map.GetDeposit(tile) == Deposit.None
            && Camp?.DistanceTo(tile) is not <= BanditBehavior.Clearing && CountTreesAround(tile) < DenseForest) Map.SetTree(tile.X, tile.Y, true);
    }
}
