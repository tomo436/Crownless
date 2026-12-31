using System.IO.Compression;
using System.Text.Json;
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

namespace Crownless.Simulation.Saving;

/// <summary>The save game is damaged or does not fit this version.</summary>
public sealed class SaveFormatException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>
/// Converts a game to text and back. The map is saved completely and not generated from the seed again,
/// so that old save games stay the same even after changes to the world generator.
/// </summary>
public static class SaveSerializer
{
    /// <summary>
    /// Version 1 contained only map and time, version 2 also buildings and residents, version 3 also resources and work,
    /// version 4 also strangers, promises and reputation, version 5 also the successor and figures for the final summary,
    /// version 6 also women. Older save games contain only men.
    /// Version 7 also rocks, iron ore, tools and weapons.
    /// Version 8 also wild animals and the wounded.
    /// Version 9 also squads and the leadership of the leader.
    /// Version 10 also professional soldiers. Older save games lack their fields, so everyone counts as a civilian.
    /// Version 11 also bandits and their camp.
    /// Version 12 also biomes. Older maps consist entirely of grassland.
    /// Version 13 also gold, salt, clothing and merchants.
    /// Version 14 also neighbouring villages.
    /// Version 15 also caravans and the relationship with neighbours.
    /// Version 16 also ambushes on caravans, raids on neighbours and squads as escorts.
    /// Version 17 also game and campaigns.
    /// Version 18 also battles for villages and captives.
    /// Version 19 also your realm and its vassals. Older save games lack their fields, so all villages are free.
    /// Version 20 also troops as tribute and revolts. Older save games lack their fields, so neither exists.
    /// Version 21 also foreign kingdoms, their envoys and armies. In older save games all villages are free, and none attacks for at least another year.
    /// Version 22 also your lord if your village is a vassal. Older save games lack the lord, so the village is free.
    /// Version 23 also wars between kingdoms and armies marching along a route. Armies from older save games go home.
    /// Version 24 also the rulers of the kingdoms. A kingdom without one crowns a new ruler.
    /// Version 25 also settlers on the road.
    /// Version 26 also alliances, allies asking for help and the pact of the kingdoms. Older save games have none of them.
    /// Version 27 also families, heirs, illness, fires and the weather. In older save games nobody is married and disasters are switched on.
    /// Version 28 also the goals reached so far and wool. Older save games have neither.
    /// </summary>
    public const int CurrentVersion = 28;

    private const int MaxTiles = 4096 * 4096;
    private const byte TreeFlag = 0x80;
    private const byte TerrainMask = 0x1F;
    private const int DepositShift = 5;
    private const int DepositMask = 0x3;
    private const int DefaultCharisma = 5;
    private const int MaxCharisma = 10;
    private const int DefaultLeadership = 5;
    private const int MaxLeadership = 10;
    private const int DefaultAdministration = 5;
    private const int MaxAdministration = 10;

    public static string Serialize(GameState state)
    {
        WorldMap map = state.Map;
        var mapData = new MapData(map.Seed, map.Width, map.Height, map.Start.X, map.Start.Y, PackTiles(map), PackBiomes(map));
        var village = new VillageData(
            Food: null,
            PackStock(state.Stock),
            state.FuelTicks,
            state.Random.State,
            state.NextResidentId,
            state.NextStructureId,
            map.Structures.Select(s => new StructureData(s.Kind, s.Position.X, s.Position.Y, s.Id, s.Priority, s.WorkDone, s.Fields, s.Product, s.Fire, s.Damage)).ToArray(),
            state.Residents.Select(PackResident).ToArray(),
            state.Reputation,
            state.TalkPartnerId,
            state.Strangers.Select(PackStranger).ToArray(),
            state.Promises.ToArray(),
            state.SuccessorId,
            new ChronicleData(state.Chronicle.MostResidents, state.Chronicle.Recruited, state.Chronicle.Deaths, state.Chronicle.Births,
                state.Chronicle.Reigns.Select(r => new ReignData(r.Name, r.IsFemale, r.StartTick, r.IsFamily)).ToArray(), state.Chronicle.Triumphs.ToArray(), state.RichYears),
            state.NextAnimalId,
            state.Animals.Select(PackAnimal).ToArray(),
            state.Squads.Select(s => new SquadData(s.Id, s.Order, s.Position.X, s.Position.Y, s.TargetId, s.Morale, s.IsRouted, s.IsProfessional, s.CaravanId, s.CampaignId, s.VassalId)).ToArray(),
            state.Bandits.Select(PackBandit).ToArray(),
            PackCamp(state.Camp),
            state.NextCampTick,
            PackMerchant(state.Merchant),
            state.NextMerchantTick,
            state.SaltedMeals,
            state.PaysSoldiers,
            state.Neighbors.Select(PackNeighbor).ToArray(),
            state.ArrivalsReplaced,
            state.Caravans.Select(PackCaravan).ToArray(),
            state.Wildlife.Shares,
            state.Campaigns.Select(PackCampaign).ToArray(),
            state.Defenders.Select(PackDefender).ToArray(),
            state.Captives.Select(c => new CaptiveData(PackResident(c.Person), c.IsOurs, c.NeighborId, c.CampaignId, c.EndTick, c.Refusals)).ToArray(),
            state.Realm is { } realm ? new RealmData(realm.Name, realm.Color) : null,
            state.Kingdoms.Select(k => new KingdomData(k.CapitalId, k.Color, k.Tribute, k.NextConquestTick, k.PeaceUntilTick, k.IsAngry, k.Payments, k.Delays, PackMarch(k.March), k.NextWarTick, PackRuler(k.Ruler))).ToArray(),
            state.Envoy is { } envoy ? new EnvoyData(PackResident(envoy.Person), envoy.KingdomId, PackGoods(envoy.Demand), PackGoods(envoy.Gift), envoy.ArmySize, envoy.LeavesTick, envoy.IsWaiting, envoy.IsLeaving) : null,
            state.Invasion is { } invasion ? new InvasionData(invasion.KingdomId, invasion.Size, invasion.State, invasion.StartsTick, invasion.Route.SelectMany(t => new[] { t.X, t.Y }).ToArray(), invasion.AttackTicks, invasion.SiegeTicks, invasion.IsPunishment) : null,
            state.TruceTick,
            state.NextFoundingTick,
            state.Lord is { } lord ? new LordData(lord.KingdomId, lord.Tribute, lord.NextEasingTick) : null,
            state.Wars.Select(w => new WarData(PackSide(w.Attacker), PackSide(w.Defender), w.StartTick)).ToArray(),
            state.Settlers.Select(s => new SettlersData(s.HomeId, s.Count, s.Center.X, s.Center.Y, PackTiles(s.Plots), s.RuinId, PackTiles(s.Route), s.Step, s.StepElapsed, PackStock(s.Supplies))).ToArray(),
            state.Plea is { } plea ? new PleaData(plea.VillageId, plea.KingdomId, plea.Strength, plea.StrikesTick, plea.State) : null,
            state.Messenger is { } messenger ? new MessengerData(PackResident(messenger.Person), messenger.VillageId, messenger.IsOffer, messenger.LeavesTick, messenger.IsWaiting, messenger.IsLeaving) : null,
            state.HasPact,
            state.Fate.State,
            new DisasterData(state.HasDisasters, state.IsEpidemic, state.EpidemicDeaths, state.StormTick, state.DroughtYear));
        return JsonSerializer.Serialize(new SaveData(CurrentVersion, state.Date.Tick, mapData, village));
    }

    /// <exception cref="SaveFormatException">The text is not a readable save game.</exception>
    public static GameState Deserialize(string text)
    {
        try
        {
            SaveData data = JsonSerializer.Deserialize<SaveData>(text) ?? throw new SaveFormatException("The save game is empty.");
            Require(data.Version <= CurrentVersion, "The save game comes from a newer version of the game.");
            Require(data.Version >= 1 && data.Tick >= 0 && data.Map is not null, "The save game is incomplete.");

            WorldMap map = UnpackMap(data.Map!, data.Version);
            var date = new GameDate(data.Tick);
            if (data.Version == 1) return AddNeighbors(AddDeposits(AddMissingVillage(map, date)));

            Require(data.Village is { Structures: not null, Residents: not null }, "The village is missing from the save game.");
            VillageData village = data.Village!;
            if (data.Version <= 2) village = AddResources(map, village);
            if (data.Version <= 3) village = AddRecruiting(village);
            if (data.Version <= 4) village = village with { Chronicle = new ChronicleData(village.Residents!.Length, 0, 0, 0, null, null, 0) };
            if (data.Version <= 7) village = village with { NextAnimalId = 1, Animals = [] };
            if (data.Version <= 8) village = AddSquads(village);
            if (data.Version <= 10) village = village with { Bandits = [] };
            if (data.Version <= 12) village = AddTrade(village);
            if (data.Version <= 13) village = village with { Neighbors = [] };
            if (data.Version <= 14) village = AddCaravans(village);
            if (data.Version <= 15) village = village with { Caravans = village.Caravans?.Select(c => c with { Stolen = PackStock(new Stock()) }).ToArray() };
            if (data.Version <= 16) village = village with { Wildlife = new Wildlife(map).Shares, Campaigns = [] };
            if (data.Version <= 17) village = AddBattles(village);
            if (data.Version <= 20) village = village with { Kingdoms = [], TruceTick = GetTruce(date) };
            if (data.Version <= 22) village = village with { Kingdoms = village.Kingdoms?.Select(k => k with { March = null }).ToArray(), Wars = [] };
            if (data.Version <= 24) village = village with { Settlers = [] };
            if (data.Version <= 26) village = AddFamilies(village);
            if (data.Version <= 27) village = village with { Chronicle = village.Chronicle is null ? null : village.Chronicle with { Triumphs = [] } };
            GameState game = UnpackVillage(map, date, village);
            if (data.Version <= 6) AddDeposits(game);
            return data.Version <= 13 ? AddNeighbors(game) : game;
        }
        catch (Exception e) when (e is JsonException or FormatException or InvalidDataException or EndOfStreamException)
        {
            throw new SaveFormatException("The save game is damaged.", e);
        }
    }

    /// <summary>An old village gets another year to prepare.</summary>
    private static long GetTruce(GameDate date) => Math.Max(KingdomBehavior.TruceTicks, date.Tick + GameDate.TicksPerYear);

    /// <summary>Up to version 26 everyone was single. The current leader founds the ruling family.</summary>
    private static VillageData AddFamilies(VillageData old)
    {
        ResidentData? leader = old.Residents!.FirstOrDefault(r => r.IsLeader);
        return old with
        {
            Fate = old.Random ^ GameState.FateSeed,
            Disasters = new DisasterData(AreEnabled: true, IsEpidemic: false, 0, 0, 0),
            Chronicle = old.Chronicle is null ? null : old.Chronicle with { Reigns = leader is null ? [] : [new ReignData(leader.Name, leader.IsFemale, 0, IsFamily: true)] },
            Residents = old.Residents!.Select(Grow).ToArray(),
            Strangers = old.Strangers?.Select(s => s.Person is null ? s : s with { Person = Grow(s.Person) }).ToArray(),
            Captives = old.Captives?.Select(c => c.Person is null ? c : c with { Person = Grow(c.Person) }).ToArray(),
            Merchant = old.Merchant?.Person is null ? old.Merchant : old.Merchant with { Person = Grow(old.Merchant.Person) },
            Envoy = old.Envoy?.Person is null ? old.Envoy : old.Envoy with { Person = Grow(old.Envoy.Person) },
            Messenger = old.Messenger?.Person is null ? old.Messenger : old.Messenger with { Person = Grow(old.Messenger.Person) },
        };

        static ResidentData Grow(ResidentData person) => person with { Administration = DefaultAdministration, IsOfRulingFamily = person.IsLeader };
    }

    private static VillageData AddBattles(VillageData village) => village with
    {
        Defenders = [],
        Captives = [],
        Campaigns = village.Campaigns?.Select(c => c with { Cargo = PackStock(new Stock()) }).ToArray(),
    };

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new SaveFormatException(message);
    }

    /// <summary>There were no deposits up to version 6. They are placed on free tiles around the existing village.</summary>
    private static GameState AddDeposits(GameState game)
    {
        DepositPlacer.Place(game.Map);
        return game;
    }

    /// <summary>Up to version 13 the player was alone. Neighbours are placed on free land far from everything the player has built.</summary>
    private static GameState AddNeighbors(GameState game)
    {
        NeighborPlacer.Place(game);
        return game;
    }

    private static GameState AddMissingVillage(WorldMap map, GameDate date)
    {
        var game = new GameState(map, date, new GameRandom((ulong)(uint)map.Seed)) { TruceTick = GetTruce(date) };
        StartingVillage.Found(game);
        return game;
    }

    /// <summary>Version 2 only knew meals, finished buildings and no fields.</summary>
    private static VillageData AddResources(WorldMap map, VillageData old)
    {
        var structures = new List<StructureData>();
        foreach (StructureData s in old.Structures!)
        {
            Require(Enum.IsDefined(s.Kind), "A building in the save game is invalid.");
            var structure = new Structure(structures.Count + 1, s.Kind, new TilePos(s.X, s.Y));
            // A farm on the shore would have no room for fields and is dropped.
            if (structure.FieldTiles.Any(t => !map.Contains(t) || map.GetTerrain(t.X, t.Y).IsWater())) continue;

            foreach (TilePos tile in structure.FieldTiles)
            {
                map.SetTree(tile.X, tile.Y, false);
                map.SetTerrain(tile.X, tile.Y, Terrain.Field);
            }
            structures.Add(s with { Id = structure.Id, Priority = structure.Priority, WorkDone = structure.WorkDone, Fields = structure.Fields });
        }

        var stock = new int[Enum.GetValues<Resource>().Length];
        stock[(int)Resource.Bread] = old.Food ?? 0;
        stock[(int)Resource.Wood] = StartingVillage.StartingWood;
        return old with { Food = null, Stock = stock, NextStructureId = structures.Count + 1, Structures = [.. structures] };
    }

    /// <summary>Version 3 knew no strangers, no reputation and no charisma.</summary>
    private static VillageData AddRecruiting(VillageData old) => old with
    {
        Residents = old.Residents!.Select(r => r with { Charisma = DefaultCharisma }).ToArray(),
        Reputation = GameState.StartingReputation,
        Strangers = [],
        Promises = [],
    };

    /// <summary>Version 8 knew no squads and no leadership.</summary>
    private static VillageData AddSquads(VillageData old) => old with
    {
        Residents = old.Residents!.Select(r => r with { Leadership = DefaultLeadership }).ToArray(),
        Strangers = old.Strangers?.Select(s => s with { Person = s.Person is null ? null : s.Person with { Leadership = DefaultLeadership } }).ToArray(),
        Squads = [],
    };

    /// <summary>Up to version 12 there were fewer goods and no pay. The first merchant comes the next morning.</summary>
    private static VillageData AddTrade(VillageData old)
    {
        return old with
        {
            Stock = Extend(old.Stock),
            Camp = old.Camp is null ? null : old.Camp with { Loot = Extend(old.Camp.Loot), Plundered = Extend(old.Camp.Plundered) },
            PaysSoldiers = true,
        };

        static int[] Extend(int[]? amounts)
        {
            int count = Enum.GetValues<Resource>().Length;
            Require(amounts is not null && amounts.Length <= count, "A stock in the save game is invalid.");
            return [.. amounts!, .. new int[count - amounts!.Length]];
        }
    }

    /// <summary>Up to version 14 no neighbouring village had an opinion of the player.</summary>
    private static VillageData AddCaravans(VillageData old) => old with
    {
        Neighbors = old.Neighbors?.Select(n => n with { Relation = Neighbor.StartingRelation }).ToArray(),
        Caravans = [],
    };

    private static GameState UnpackVillage(WorldMap map, GameDate date, VillageData data)
    {
        Require(data.FuelTicks >= 0 && data.SaltedMeals >= 0 && data.ArrivalsReplaced >= 0, "The stock in the save game is invalid.");
        foreach (StructureData structure in data.Structures!) map.AddStructure(UnpackStructure(map, structure));

        Require(data.Disasters is { EpidemicDeaths: >= 0, StormTick: >= 0, DroughtYear: >= 0 }, "The weather in the save game is invalid.");
        var game = new GameState(map, date, new GameRandom(data.Random), new GameRandom(data.Fate))
        {
            HasDisasters = data.Disasters!.AreEnabled,
            IsEpidemic = data.Disasters.IsEpidemic,
            EpidemicDeaths = data.Disasters.EpidemicDeaths,
            StormTick = data.Disasters.StormTick,
            DroughtYear = data.Disasters.DroughtYear,
            FuelTicks = data.FuelTicks,
            NextResidentId = data.NextResidentId,
            NextStructureId = data.NextStructureId,
            Reputation = data.Reputation,
            TalkPartnerId = data.TalkPartnerId,
            SuccessorId = data.SuccessorId,
            NextAnimalId = data.NextAnimalId,
            NextCampTick = data.NextCampTick,
            NextMerchantTick = data.NextMerchantTick,
            SaltedMeals = data.SaltedMeals,
            PaysSoldiers = data.PaysSoldiers,
            ArrivalsReplaced = data.ArrivalsReplaced,
            TruceTick = data.TruceTick,
            NextFoundingTick = data.NextFoundingTick,
        };
        Require(data.Wildlife is not null && data.Wildlife.Length == game.Wildlife.Shares.Length && data.Wildlife.All(s => s is >= 0 and <= 1), "The wildlife in the save game is invalid.");
        data.Wildlife!.CopyTo(game.Wildlife.Shares, 0);
        // Before the people, because their paths lead around the houses.
        Require(data.Neighbors is not null, "The neighbouring villages in the save game are invalid.");
        foreach (NeighborData neighbor in data.Neighbors!) game.AddNeighbor(UnpackNeighbor(map, date, neighbor));
        Require(game.Neighbors.Select(n => n.Id).Distinct().Count() == game.Neighbors.Count, "The neighbouring villages in the save game are not unique.");
        if (data.Realm is { } realm)
        {
            Require(!string.IsNullOrWhiteSpace(realm.Name) && realm.Name.Length <= Realm.MaxNameLength && realm.Color is >= 0 and < Realm.Colors, "Your realm in the save game is invalid.");
            game.Realm = new Realm { Name = realm.Name!, Color = realm.Color };
        }
        Require(game.Realm is not null || !game.Vassals.Any(), "Your realm is missing from the save game.");
        UnpackKingdoms(game, data.Kingdoms);
        UnpackWars(game, data.Wars);
        UnpackSettlers(game, data.Settlers);
        if (data.Lord is { } lord)
        {
            Require(game.FindKingdom(lord.KingdomId) is not null && Enum.IsDefined(lord.Tribute), "Your lord in the save game is invalid.");
            game.Lord = new Lord { KingdomId = lord.KingdomId, Tribute = lord.Tribute, NextEasingTick = lord.NextEasingTick };
        }
        game.Envoy = UnpackEnvoy(game, data.Envoy);
        game.Invasion = UnpackInvasion(game, data.Invasion);
        game.Plea = UnpackPlea(game, data.Plea);
        game.Messenger = UnpackMessenger(game, data.Messenger);
        Require(!data.HasPact || game.Kingdoms.Count == Kingdom.MaxCount, "The pact of the kingdoms in the save game is invalid.");
        game.HasPact = data.HasPact;
        UnpackStock(game.Stock, data.Stock);
        foreach (ResidentData resident in data.Residents!) game.AddResident(UnpackResident(map, date, resident));
        Require(data.Strangers is not null && data.Promises is not null && data.Reputation is >= 0 and <= 100, "The strangers in the save game are invalid.");
        foreach (StrangerData stranger in data.Strangers!) game.AddStranger(UnpackStranger(map, date, stranger));
        game.Merchant = UnpackMerchant(map, date, data.Merchant);
        foreach (Promise promise in data.Promises!)
        {
            Require(promise is not null && Enum.IsDefined(promise.Wish), "A promise in the save game is invalid.");
            game.OpenPromises.Add(promise!);
        }
        Require(data.Animals is not null, "The animals in the save game are invalid.");
        foreach (AnimalData animal in data.Animals!) game.AddAnimal(UnpackAnimal(map, animal));
        Require(data.Bandits is not null, "The bandits in the save game are invalid.");
        foreach (BanditData bandit in data.Bandits!) game.AddBandit(UnpackBandit(map, bandit));
        game.Camp = UnpackCamp(map, data.Camp);
        Require(data.Defenders is not null, "The defenders in the save game are invalid.");
        foreach (DefenderData defender in data.Defenders!) game.AddDefender(UnpackDefender(game, defender));
        Require(AreUnique(game.Enemies.Select(e => e.Id), game.NextAnimalId), "The animals and bandits in the save game are not unique.");
        Require(data.Squads is not null, "The squads in the save game are invalid.");
        foreach (SquadData squad in data.Squads!) game.AddSquad(UnpackSquad(map, squad));
        Require(game.Squads.Select(s => s.Id).Distinct().Count() == game.Squads.Count, "The squads in the save game are not unique.");
        Require(
            game.People.All(r => r.SquadId == 0 || (!r.IsLeader && game.FindSquad(r.SquadId) is not null)),
            "A resident in the save game belongs to no squad.");
        Require(
            game.People.All(r => r.Soldier == SoldierKind.None || (!r.IsLeader && map.FindStructure(r.EmployerId ?? 0) is { Kind: StructureKind.Barracks })),
            "A soldier in the save game belongs to no barracks.");
        Require(
            game.Residents.All(r => r.SquadId == 0 || game.FindSquad(r.SquadId)!.IsProfessional == r.IsTrainedSoldier),
            "A squad in the save game mixes soldiers and militia.");
        Require(
            game.Squads.All(s => s.VassalId == 0 || (!s.IsProfessional && game.FindNeighbor(s.VassalId) is not null))
                && game.Residents.All(r => (r.LevyOf == 0 || (r is { IsLeader: false, Soldier: SoldierKind.None } && game.FindNeighbor(r.LevyOf) is not null)) && (r.SquadId == 0 || game.FindSquad(r.SquadId)!.VassalId == r.LevyOf))
                && game.People.Except(game.Residents).All(r => r.LevyOf == 0),
            "A vassal's squad in the save game is invalid.");
        Require(data.Caravans is not null, "The caravans in the save game are invalid.");
        foreach (CaravanData caravan in data.Caravans!) game.AddCaravan(UnpackCaravan(game, caravan));
        Require(game.Caravans.Select(c => c.Id).Distinct().Count() == game.Caravans.Count, "The caravans in the save game are not unique.");
        Require(
            game.People.All(r => r.CaravanId == 0 ? !r.IsEscort : (r.IsEscort || (r.SquadId == 0 && r.Soldier == SoldierKind.None)) && game.Residents.Contains(r) && game.FindCaravan(r.CaravanId) is not null),
            "A resident in the save game belongs to no caravan.");
        Require(
            game.Squads.All(s => s.CaravanId == 0 || game.FindCaravan(s.CaravanId) is not null) && game.Residents.All(r => r.SquadId == 0 || game.FindSquad(r.SquadId)!.CaravanId == r.CaravanId),
            "A squad in the save game escorts an unknown caravan.");
        Require(data.Campaigns is not null, "The campaigns in the save game are invalid.");
        foreach (CampaignData campaign in data.Campaigns!) game.AddCampaign(UnpackCampaign(game, campaign));
        Require(game.Campaigns.Select(c => c.Id).Distinct().Count() == game.Campaigns.Count, "The campaigns in the save game are not unique.");
        Require(
            game.People.All(r => r.CampaignId == 0 || (r.CaravanId == 0 && game.Residents.Contains(r) && game.FindCampaign(r.CampaignId) is not null)),
            "A resident in the save game belongs to no campaign.");
        Require(
            game.Squads.All(s => s.CampaignId == 0 || (s.CaravanId == 0 && game.FindCampaign(s.CampaignId) is not null)) && game.Residents.All(r => r.SquadId == 0 || game.FindSquad(r.SquadId)!.CampaignId == r.CampaignId),
            "A squad in the save game belongs to an unknown campaign.");
        Require(
            game.Defenders.All(d => d.IsInvader ? game.Invasion is { Route.Count: > 0 } : d.IsLeaving || game.FindNeighbor(d.NeighborId)!.Battle is not null),
            "A battle in the save game is invalid.");
        Require(data.Captives is not null, "The captives in the save game are invalid.");
        foreach (CaptiveData captive in data.Captives!) game.AddCaptive(UnpackCaptive(game, captive));
        foreach (Resident resident in game.Residents)
        {
            resident.IsTravelling = game.FindCaravan(resident.CaravanId) is { State: not CaravanState.Gathering }
                || (game.FindCampaign(resident.CampaignId) is { } campaign && CampaignBehavior.IsOnRoad(campaign, resident));
        }
        Require(game.Residents.Count(r => r.IsLeader) <= 1, "There are several leaders in the save game.");
        Require(data.Chronicle is { MostResidents: >= 0, Recruited: >= 0, Deaths: >= 0, Births: >= 0, Reigns: not null } && data.Chronicle.Reigns.All(r => !string.IsNullOrWhiteSpace(r.Name)), "The summary in the save game is invalid.");
        game.Chronicle.MostResidents = data.Chronicle!.MostResidents;
        game.Chronicle.Recruited = data.Chronicle.Recruited;
        game.Chronicle.Deaths = data.Chronicle.Deaths;
        game.Chronicle.Births = data.Chronicle.Births;
        foreach (ReignData reign in data.Chronicle.Reigns!) game.Chronicle.Add(new Reign(reign.Name!, reign.IsFemale, reign.StartTick, reign.IsFamily));
        Triumph[]? triumphs = data.Chronicle.Triumphs;
        Require(
            data.Chronicle.RichYears >= 0 && triumphs is not null && triumphs.All(t => t is { Tick: >= 0 } && Enum.IsDefined(t.Goal)) && triumphs.DistinctBy(t => t.Goal).Count() == triumphs.Length,
            "The goals in the save game are invalid.");
        foreach (Triumph triumph in triumphs!) game.Chronicle.Add(triumph);
        game.RichYears = data.Chronicle.RichYears;
        Require(AreUnique(game.People.Select(r => r.Id), game.NextResidentId), "The residents in the save game are not unique.");
        Require(AreUnique(map.Structures.Select(s => s.Id), game.NextStructureId), "The buildings in the save game are not unique.");
        return game;

        static bool AreUnique(IEnumerable<int> ids, int nextId)
        {
            var seen = new HashSet<int>();
            return ids.All(id => id > 0 && id < nextId && seen.Add(id));
        }
    }

    private static Squad UnpackSquad(WorldMap map, SquadData data)
    {
        bool isValid = data.Id > 0 && Enum.IsDefined(data.Order) && map.Contains(data.X, data.Y) && data.Morale is >= 0 and <= Squad.MaxMorale;
        Require(isValid, "A squad in the save game is invalid.");
        return new Squad
        {
            Id = data.Id,
            Order = data.Order,
            Position = new TilePos(data.X, data.Y),
            TargetId = data.TargetId,
            Morale = data.Morale,
            IsRouted = data.IsRouted,
            IsProfessional = data.IsProfessional,
            CaravanId = data.CaravanId,
            CampaignId = data.CampaignId,
            VassalId = data.VassalId,
        };
    }

    private static Structure UnpackStructure(WorldMap map, StructureData data)
    {
        Require(Enum.IsDefined(data.Kind), "A building in the save game is invalid.");
        var structure = new Structure(data.Id, data.Kind, new TilePos(data.X, data.Y)) { Priority = data.Priority, WorkDone = data.WorkDone, Fire = data.Fire, Damage = data.Damage };
        FieldState[] fields = data.Fields ?? [];
        bool isValid = map.CanRestore(structure)
            && Enum.IsDefined(data.Priority)
            && (data.Product is null ? structure.Product is null : Recipe.ProductsOf(data.Kind).Contains(data.Product.Value))
            && data.WorkDone >= 0 && data.WorkDone <= structure.Info.BuildWork
            && data.Fire is >= 0 and <= Disasters.FireBehavior.MaxFire && data.Damage is >= 0 and <= 1
            && fields.Length == structure.Fields.Length && fields.All(Enum.IsDefined);
        Require(isValid, "A building in the save game is invalid.");
        fields.CopyTo(structure.Fields, 0);
        structure.Product = data.Product;
        return structure;
    }

    private static ResidentData PackResident(Resident r) => new(
        r.Id, r.Name, r.IsLeader, r.Look, r.BornTick, r.Traits.ToArray(),
        r.Satiety, r.Warmth, r.Health, r.Contentment,
        r.Activity, r.WaitTicks, r.Tile.X, r.Tile.Y,
        PackPath(r), r.StepElapsed, r.StepDuration,
        r.EmployerId,
        r.Task.Kind == TaskKind.None ? null : new TaskData(r.Task.Kind, r.Task.StructureId, r.Task.Target.X, r.Task.Target.Y),
        r.Carrying is { } goods ? new GoodsData(goods.Resource, goods.Amount) : null,
        r.Charisma, r.IsFemale, r.ToolUses,
        r.IsWounded, r.TargetId, r.AttackCooldown, r.SquadId, r.Post.X, r.Post.Y, r.Weapon, r.Leadership, r.Soldier, r.Training, r.KilledBy,
        r.IsPaid, r.ClothesTicks, r.HasSaltedFood, r.CaravanId, r.IsEscort, r.CampaignId, r.LevyOf,
        r.IsChild, r.MotherId, r.FatherId, r.SpouseId, r.IsOfRulingFamily, r.Administration, r.SickTicks, r.ImmuneUntilTick);

    private static int[] PackPath(Creature creature) => creature.Path.SelectMany(t => new[] { t.X, t.Y }).ToArray();

    private static AnimalData PackAnimal(Animal a) => new(
        a.Id, a.Kind, a.Health, a.WaitTicks, a.Tile.X, a.Tile.Y, PackPath(a), a.StepElapsed, a.StepDuration,
        a.TargetId, a.AttackCooldown, a.Home.X, a.Home.Y, a.LeavesTick, a.IsLeaving);

    private static Animal UnpackAnimal(WorldMap map, AnimalData data)
    {
        Require(Enum.IsDefined(data.Kind), "An animal in the save game is invalid.");
        var tile = new TilePos(data.X, data.Y);
        List<TilePos>? steps = UnpackPath(map, tile, data.Path, data.StepElapsed, data.StepDuration);
        var animal = new Animal(data.Kind)
        {
            Id = data.Id,
            Health = data.Health,
            WaitTicks = data.WaitTicks,
            Tile = tile,
            Path = new Queue<TilePos>(steps ?? []),
            StepElapsed = data.StepElapsed,
            StepDuration = data.StepDuration,
            TargetId = data.TargetId,
            AttackCooldown = data.AttackCooldown,
            Home = new TilePos(data.HomeX, data.HomeY),
            LeavesTick = data.LeavesTick,
            HasGivenUp = data.IsLeaving,
        };
        bool isValid = steps is not null && data.Health > 0 && data.Health <= animal.MaxHealth
            && data.WaitTicks >= 0 && data.AttackCooldown >= 0 && map.Contains(animal.Home);
        Require(isValid, "An animal in the save game is invalid.");
        return animal;
    }

    private static BanditData PackBandit(Bandit b) => new(
        b.Id, b.Health, b.WaitTicks, b.Tile.X, b.Tile.Y, PackPath(b), b.StepElapsed, b.StepDuration,
        b.TargetId, b.AttackCooldown, b.State, b.Look, b.Carrying is { } goods ? new GoodsData(goods.Resource, goods.Amount) : null, b.SearchTicks, b.CaravanId);

    private static Bandit UnpackBandit(WorldMap map, BanditData data)
    {
        var tile = new TilePos(data.X, data.Y);
        List<TilePos>? steps = UnpackPath(map, tile, data.Path, data.StepElapsed, data.StepDuration);
        bool isValid = steps is not null && Enum.IsDefined(data.State) && data.Health > 0 && data.Health <= Bandit.FullHealth
            && data.WaitTicks >= 0 && data.AttackCooldown >= 0 && data.Look >= 0 && data.SearchTicks >= 0
            && (data.State == BanditState.Ambushing ? data.CaravanId > 0 : data.CaravanId >= 0)
            && (data.Carrying is null || IsValid(data.Carrying));
        Require(isValid, "A bandit in the save game is invalid.");
        return new Bandit
        {
            Id = data.Id,
            Health = data.Health,
            WaitTicks = data.WaitTicks,
            Tile = tile,
            Path = new Queue<TilePos>(steps!),
            StepElapsed = data.StepElapsed,
            StepDuration = data.StepDuration,
            TargetId = data.TargetId,
            AttackCooldown = data.AttackCooldown,
            State = data.State,
            Look = data.Look,
            Carrying = data.Carrying is { } goods ? new Goods(goods.Resource, goods.Amount) : null,
            SearchTicks = data.SearchTicks,
            CaravanId = data.CaravanId,
        };
    }

    private static DefenderData PackDefender(Defender d) => new(
        d.Id, d.NeighborId, d.Health, d.WaitTicks, d.Tile.X, d.Tile.Y, PackPath(d), d.StepElapsed, d.StepDuration,
        d.TargetId, d.AttackCooldown, d.State, d.Weapon, d.Look, d.IsFemale, d.Post.X, d.Post.Y, d.IsInvader);

    private static Defender UnpackDefender(GameState game, DefenderData data)
    {
        var tile = new TilePos(data.X, data.Y);
        List<TilePos>? steps = UnpackPath(game.Map, tile, data.Path, data.StepElapsed, data.StepDuration);
        bool isValid = steps is not null && Enum.IsDefined(data.State) && Enum.IsDefined(data.Weapon) && data.Health is > 0 and <= Defender.FullHealth
            && data.WaitTicks >= 0 && data.AttackCooldown >= 0 && data.Look >= 0 && game.FindNeighbor(data.NeighborId) is not null && game.Map.Contains(data.PostX, data.PostY);
        Require(isValid, "A defender in the save game is invalid.");
        return new Defender
        {
            Id = data.Id,
            NeighborId = data.NeighborId,
            Health = data.Health,
            WaitTicks = data.WaitTicks,
            Tile = tile,
            Path = new Queue<TilePos>(steps!),
            StepElapsed = data.StepElapsed,
            StepDuration = data.StepDuration,
            TargetId = data.TargetId,
            AttackCooldown = data.AttackCooldown,
            State = data.State,
            Weapon = data.Weapon,
            Look = data.Look,
            IsFemale = data.IsFemale,
            Post = new TilePos(data.PostX, data.PostY),
            IsInvader = data.IsInvader,
        };
    }

    private static Captive UnpackCaptive(GameState game, CaptiveData data)
    {
        bool isValid = data.Person is { IsLeader: false, SquadId: 0, CaravanId: 0, CampaignId: 0, Soldier: SoldierKind.None } && (data.Person.LevyOf == 0 || (data.IsOurs && game.FindNeighbor(data.Person.LevyOf) is not null))
            && game.FindNeighbor(data.NeighborId) is not null && data.EndTick >= 0 && data.Refusals >= 0
            && (data.CampaignId == 0 || (!data.IsOurs && game.FindCampaign(data.CampaignId) is not null));
        Require(isValid, "A captive in the save game is invalid.");
        return new Captive
        {
            Person = UnpackResident(game.Map, game.Date, data.Person!),
            IsOurs = data.IsOurs,
            NeighborId = data.NeighborId,
            CampaignId = data.CampaignId,
            EndTick = data.EndTick,
            Refusals = data.Refusals,
        };
    }

    private static CampData? PackCamp(BanditCamp? camp) => camp is null ? null : new(
        camp.Position.X, camp.Position.Y, PackStock(camp.Loot), PackStock(camp.Plundered), camp.NextRaidTick,
        camp.Demand.Select(g => new GoodsData(g.Resource, g.Amount)).ToArray(), camp.HasRefused, camp.RaidSize, camp.EmptyDays, camp.Payments);

    private static BanditCamp? UnpackCamp(WorldMap map, CampData? data)
    {
        if (data is null) return null;
        bool isValid = map.Contains(data.X, data.Y) && map.Contains(data.X + BanditCamp.Size, data.Y + BanditCamp.Size)
            && data.Demand is not null && data.Demand.All(IsValid) && data.RaidSize >= 0 && data.EmptyDays >= 0 && data.Payments >= 0;
        Require(isValid, "The bandit camp in the save game is invalid.");
        var camp = new BanditCamp
        {
            Position = new TilePos(data.X, data.Y),
            NextRaidTick = data.NextRaidTick,
            Demand = data.Demand!.Select(g => new Goods(g.Resource, g.Amount)).ToList(),
            HasRefused = data.HasRefused,
            RaidSize = data.RaidSize,
            EmptyDays = data.EmptyDays,
            Payments = data.Payments,
        };
        UnpackStock(camp.Loot, data.Loot);
        UnpackStock(camp.Plundered, data.Plundered);
        return camp;
    }

    private static int[] PackStock(Stock stock) => Enum.GetValues<Resource>().Select(r => stock[r]).ToArray();

    private static void UnpackStock(Stock stock, int[]? amounts)
    {
        Resource[] resources = Enum.GetValues<Resource>();
        Require(amounts is not null && amounts.Length >= (int)Resource.Wool && amounts.Length <= resources.Length && amounts.All(a => a >= 0), "A stock in the save game is invalid.");
        // Goods added in later versions are missing at the end.
        for (int i = 0; i < amounts!.Length; i++) stock[resources[i]] = amounts[i];
    }

    private static bool IsValid(GoodsData goods) => Enum.IsDefined(goods.Resource) && goods.Amount > 0;

    /// <returns>The tiles of the route, or null if it cannot be walked.</returns>
    private static List<TilePos>? UnpackPath(WorldMap map, TilePos start, int[]? path, int stepElapsed, int stepDuration)
    {
        path ??= [];
        if (path.Length % 2 != 0) return null;
        List<TilePos> steps = path.Chunk(2).Select(p => new TilePos(p[0], p[1])).ToList();
        bool isValid = steps.Prepend(start).All(map.IsWalkable)
            && steps.Prepend(start).Zip(steps).All(s => Math.Abs(s.First.X - s.Second.X) <= 1 && Math.Abs(s.First.Y - s.Second.Y) <= 1)
            && stepElapsed >= 0
            && (steps.Count == 0 || stepElapsed < stepDuration);
        return isValid ? steps : null;
    }

    private static StrangerData PackStranger(Stranger s) => new(
        PackResident(s.Person), s.Kind, s.Wish, s.Camp.X, s.Camp.Y, s.LeavesTick,
        s.IsWishKnown, s.HasEaten, s.FailedOffers, s.IsLeaving, s.Origin);

    private static Stranger UnpackStranger(WorldMap map, GameDate date, StrangerData data)
    {
        bool isValid = data.Person is { IsLeader: false }
            && Enum.IsDefined(data.Kind) && Enum.IsDefined(data.Wish)
            && map.Contains(data.CampX, data.CampY)
            && data.FailedOffers >= 0;
        Require(isValid, "A stranger in the save game is invalid.");
        return new Stranger
        {
            Person = UnpackResident(map, date, data.Person!),
            Kind = data.Kind,
            Wish = data.Wish,
            Origin = data.Origin,
            Camp = new TilePos(data.CampX, data.CampY),
            LeavesTick = data.LeavesTick,
            IsWishKnown = data.IsWishKnown,
            HasEaten = data.HasEaten,
            FailedOffers = data.FailedOffers,
            IsLeaving = data.IsLeaving,
        };
    }

    private static NeighborData PackNeighbor(Neighbor n) => new(
        n.Id, n.Name, n.Biome, n.Center.X, n.Center.Y, n.Plots.SelectMany(p => new[] { p.X, p.Y }).ToArray(), n.HouseCount, n.Residents, n.ResidentsAtNewYear,
        PackStock(n.Stock), n.Mood, n.Harvest, n.HungryDays, n.LastVisit is { } visit ? new VisitData(visit.Tick, visit.Residents, PackStock(visit.Stock)) : null, n.Relation, n.LastRaidTick,
        n.Battle is { } b ? new BattleData(b.CampaignId, b.Defenders, b.IsWon, b.QuietTicks, b.IsRevolt) : null, n.WoundedFighters,
        n.Vassalage is { } v ? PackBond(v) : null, n.NextTalkTick,
        n.Fealty is { } f ? new FealtyData(f.LordId, PackBond(f.Bond)) : null,
        n.Alliance?.Trust);

    private static VassalageData PackBond(Vassalage v) => new(v.Loyalty, v.Gold, v.Goods, v.Troops, v.KnownUnrest);

    private static Vassalage UnpackBond(VassalageData data) => new() { Loyalty = data.Loyalty, Gold = data.Gold, Goods = data.Goods, Troops = data.Troops, KnownUnrest = data.KnownUnrest };

    private static bool IsValid(VassalageData bond) => bond.Loyalty is >= 0 and <= Vassalage.MaxLoyalty
        && Enum.IsDefined(bond.Gold) && Enum.IsDefined(bond.Goods) && Enum.IsDefined(bond.Troops) && Enum.IsDefined(bond.KnownUnrest);

    private static Neighbor UnpackNeighbor(WorldMap map, GameDate date, NeighborData data)
    {
        bool isValid = data.Id > 0 && !string.IsNullOrWhiteSpace(data.Name) && Enum.IsDefined(data.Biome)
            && data.Plots is not null && data.Plots.Length % 2 == 0
            && data.HouseCount >= 0 && data.HouseCount <= data.Plots.Length / 2
            && data.Residents >= 0 && data.Residents <= data.HouseCount * Neighbor.ResidentsPerHouse && data.ResidentsAtNewYear >= 0
            && data.Mood is >= 0 and <= 100 && data.Relation is >= 0 and <= 100 && data.Harvest is > 0 and < 10 && data.HungryDays >= 0 && (data.LastRaidTick is not { } raid || (raid >= 0 && raid <= date.Tick))
            && data.WoundedFighters >= 0 && data.Battle is null or { CampaignId: > 0, Defenders: >= 0, QuietTicks: >= 0 }
            && data.AllianceTrust is null or (>= 0 and <= Alliance.MaxTrust) && data.NextTalkTick >= 0 && (data.Vassalage is null || IsValid(data.Vassalage))
            && (data.Fealty is null || (data.Fealty.Bond is not null && IsValid(data.Fealty.Bond) && data.Vassalage is null && data.Fealty.LordId != data.Id))
            && (data.Battle is not { IsRevolt: true } revolt || (data.Vassalage is not null && !revolt.IsWon))
            && (data.LastVisit is null || (data.LastVisit.Residents > 0 && data.LastVisit.Tick >= 0 && data.LastVisit.Tick <= date.Tick));
        Require(isValid, "A neighbouring village in the save game is invalid.");
        List<TilePos> plots = data.Plots!.Chunk(2).Select(p => new TilePos(p[0], p[1])).ToList();
        var center = new TilePos(data.X, data.Y);
        Require(plots.Prepend(center).All(p => WorldMap.GetArea(p).All(map.IsWalkable)), "A neighbouring village in the save game stands in an impossible place.");

        Visit? visit = null;
        if (data.LastVisit is { } last)
        {
            visit = new Visit(last.Tick, last.Residents, new Stock());
            UnpackStock(visit.Stock, last.Stock);
        }
        var neighbor = new Neighbor
        {
            Id = data.Id,
            Name = data.Name!,
            Biome = data.Biome,
            Center = center,
            Plots = plots,
            HouseCount = data.HouseCount,
            Residents = data.Residents,
            ResidentsAtNewYear = data.ResidentsAtNewYear,
            Mood = data.Mood,
            Harvest = data.Harvest,
            HungryDays = data.HungryDays,
            LastVisit = visit,
            Relation = data.Relation,
            LastRaidTick = data.LastRaidTick,
            Battle = data.Battle is { } battle ? new Battle { CampaignId = battle.CampaignId, Defenders = battle.Defenders, IsWon = battle.IsWon, QuietTicks = battle.QuietTicks, IsRevolt = battle.IsRevolt } : null,
            WoundedFighters = data.WoundedFighters,
            Vassalage = data.Vassalage is { } bound ? UnpackBond(bound) : null,
            Fealty = data.Fealty is { } fealty ? new Fealty { LordId = fealty.LordId, Bond = UnpackBond(fealty.Bond!) } : null,
            NextTalkTick = data.NextTalkTick,
            Alliance = data.AllianceTrust is { } trust ? new Alliance { Trust = trust } : null,
        };
        UnpackStock(neighbor.Stock, data.Stock);
        return neighbor;
    }

    private static void UnpackKingdoms(GameState game, KingdomData[]? kingdoms)
    {
        Require(kingdoms is not null && kingdoms.Length <= Kingdom.MaxCount, "The foreign kingdoms in the save game are invalid.");
        foreach (KingdomData data in kingdoms!)
        {
            bool isValid = game.FindNeighbor(data.CapitalId) is { Vassalage: null, Fealty: null } && game.FindKingdom(data.CapitalId) is null
                && data.Color is >= 0 and < Kingdom.MaxCount && game.Kingdoms.All(k => k.Color != data.Color) && Enum.IsDefined(data.Tribute)
                && data.Payments >= 0 && data.Delays >= 0
                && (data.Ruler is null || (!string.IsNullOrWhiteSpace(data.Ruler.Name) && data.Ruler.BornTick <= game.Date.Tick));
            Require(isValid, "A foreign kingdom in the save game is invalid.");
            game.AddKingdom(new Kingdom
            {
                CapitalId = data.CapitalId,
                Color = data.Color,
                Tribute = data.Tribute,
                NextConquestTick = data.NextConquestTick,
                PeaceUntilTick = data.PeaceUntilTick,
                IsAngry = data.IsAngry,
                Payments = data.Payments,
                Delays = data.Delays,
                March = UnpackMarch(game, data.March),
                NextWarTick = data.NextWarTick,
                Ruler = data.Ruler is { } ruler ? UnpackRuler(ruler) : null!,
            });
        }
        Require(game.Neighbors.All(n => n.Fealty is null || game.FindKingdom(n.Fealty.LordId) is not null), "A vassal in the save game has no lord.");
    }

    private static MarchData? PackMarch(March? march) => march is null ? null : new MarchData(
        march.VillageId, march.IsWar, march.StartsTick, march.Route.SelectMany(t => new[] { t.X, t.Y }).ToArray(),
        march.Contingents.SelectMany(c => new[] { c.VillageId, c.Count }).ToArray(), march.Step, march.StepElapsed, march.IsReturning);

    private static March? UnpackMarch(GameState game, MarchData? data)
    {
        if (data is null) return null;
        bool isValid = game.FindNeighbor(data.VillageId) is not null && data.Route is { Length: >= 4 } && data.Route.Length % 2 == 0
            && data.Contingents is not null && data.Contingents.Length % 2 == 0 && data.Step >= 0 && data.Step < data.Route.Length / 2 && data.StepElapsed >= 0;
        Require(isValid, "An army of a foreign kingdom in the save game is invalid.");
        List<TilePos> route = data.Route!.Chunk(2).Select(p => new TilePos(p[0], p[1])).ToList();
        List<Contingent> contingents = data.Contingents!.Chunk(2).Select(p => new Contingent(p[0], p[1])).ToList();
        isValid = route.All(game.Map.Contains) && contingents.All(c => c.Count > 0 && game.FindNeighbor(c.VillageId) is not null)
            && contingents.DistinctBy(c => c.VillageId).Count() == contingents.Count;
        Require(isValid, "An army of a foreign kingdom in the save game is invalid.");
        foreach (Contingent contingent in contingents) game.FindNeighbor(contingent.VillageId)!.AwayFighters += contingent.Count;
        return new March
        {
            VillageId = data.VillageId,
            IsWar = data.IsWar,
            StartsTick = data.StartsTick,
            Route = route,
            Contingents = contingents,
            Step = data.Step,
            StepElapsed = data.StepElapsed,
            IsReturning = data.IsReturning,
        };
    }

    private static int[] PackTiles(IEnumerable<TilePos> tiles) => tiles.SelectMany(t => new[] { t.X, t.Y }).ToArray();

    private static void UnpackSettlers(GameState game, SettlersData[]? groups)
    {
        Require(groups is not null, "The settlers are missing from the save game.");
        foreach (SettlersData data in groups!)
        {
            bool isValid = (data.HomeId == 0 || game.FindNeighbor(data.HomeId) is not null) && data.Count is >= Settlers.MinCount and <= Settlers.MaxCount
                && (data.RuinId == 0 || (game.FindNeighbor(data.RuinId) is { IsAbandoned: true } && game.Settlers.All(s => s.RuinId != data.RuinId)))
                && data.Plots is { Length: >= 2 } && data.Plots.Length % 2 == 0 && data.Route is { Length: >= 2 } && data.Route.Length % 2 == 0
                && data.Step >= 0 && data.Step < data.Route.Length / 2 && data.StepElapsed >= 0;
            Require(isValid, "The settlers in the save game are invalid.");
            var settlers = new Settlers
            {
                HomeId = data.HomeId,
                Count = data.Count,
                Center = new TilePos(data.X, data.Y),
                Plots = data.Plots!.Chunk(2).Select(p => new TilePos(p[0], p[1])).ToList(),
                RuinId = data.RuinId,
                Route = data.Route!.Chunk(2).Select(p => new TilePos(p[0], p[1])).ToList(),
                Step = data.Step,
                StepElapsed = data.StepElapsed,
            };
            isValid = settlers.Route.All(game.Map.Contains) && settlers.Plots.Append(settlers.Center).All(p => WorldMap.GetArea(p).All(game.Map.Contains));
            Require(isValid, "The settlers in the save game are invalid.");
            UnpackStock(settlers.Supplies, data.Supplies);
            game.AddSettlers(settlers);
        }
    }

    private static WarSideData PackSide(WarSide side) => new(side.KingdomId, side.Weariness, side.NextMarchTick);

    private static void UnpackWars(GameState game, WarData[]? wars)
    {
        Require(wars is not null, "The wars are missing from the save game.");
        foreach (WarData data in wars!)
        {
            bool isValid = data is { Attacker: { } a, Defender: { } d } && a.KingdomId != d.KingdomId
                && new[] { a, d }.All(s => game.FindKingdom(s.KingdomId) is { } kingdom && game.WarOf(kingdom) is null && s.Weariness is >= 0 and <= WarSide.MaxWeariness);
            Require(isValid, "A war in the save game is invalid.");
            game.AddWar(new War { Attacker = UnpackSide(data.Attacker!), Defender = UnpackSide(data.Defender!), StartTick = data.StartTick });
        }
    }

    private static WarSide UnpackSide(WarSideData data) => new() { KingdomId = data.KingdomId, Weariness = data.Weariness, NextMarchTick = data.NextMarchTick };

    private static Envoy? UnpackEnvoy(GameState game, EnvoyData? data)
    {
        if (data is null) return null;
        bool isValid = data.Person is { IsLeader: false, SquadId: 0 } && !(data.IsWaiting && data.IsLeaving) && game.FindNeighbor(data.KingdomId) is not null
            && data.Demand is not null && data.Demand.All(IsValid) && data.Gift is not null && data.Gift.All(IsValid) && data.ArmySize > 0;
        Require(isValid, "The envoy in the save game is invalid.");
        return new Envoy
        {
            Person = UnpackResident(game.Map, game.Date, data.Person!),
            KingdomId = data.KingdomId,
            Demand = UnpackGoods(data.Demand!),
            Gift = UnpackGoods(data.Gift!),
            ArmySize = data.ArmySize,
            LeavesTick = data.LeavesTick,
            IsWaiting = data.IsWaiting,
            IsLeaving = data.IsLeaving,
        };
    }

    private static Plea? UnpackPlea(GameState game, PleaData? data)
    {
        if (data is null) return null;
        bool isValid = game.FindNeighbor(data.VillageId) is { Alliance: not null } && (data.KingdomId == 0 || game.FindNeighbor(data.KingdomId) is not null)
            && data.Strength >= 0 && data.StrikesTick >= 0 && Enum.IsDefined(data.State);
        Require(isValid, "The ally asking for help in the save game is invalid.");
        return new Plea { VillageId = data.VillageId, KingdomId = data.KingdomId, Strength = data.Strength, StrikesTick = data.StrikesTick, State = data.State };
    }

    private static Messenger? UnpackMessenger(GameState game, MessengerData? data)
    {
        if (data is null) return null;
        Require(data.Person is { IsLeader: false, SquadId: 0 } && !(data.IsWaiting && data.IsLeaving) && game.FindNeighbor(data.VillageId) is not null, "The messenger in the save game is invalid.");
        return new Messenger
        {
            Person = UnpackResident(game.Map, game.Date, data.Person!),
            VillageId = data.VillageId,
            IsOffer = data.IsOffer,
            LeavesTick = data.LeavesTick,
            IsWaiting = data.IsWaiting,
            IsLeaving = data.IsLeaving,
        };
    }

    private static Invasion? UnpackInvasion(GameState game, InvasionData? data)
    {
        if (data is null) return null;
        bool isValid = game.FindNeighbor(data.KingdomId) is not null && data.Size > 0 && Enum.IsDefined(data.State) && data.AttackTicks >= 0 && data.SiegeTicks >= 0
            && data.Route is not null && data.Route.Length % 2 == 0 && (data.State == InvasionState.Preparing || data.Route.Length > 0);
        Require(isValid, "The army in the save game is invalid.");
        List<TilePos> route = data.Route!.Chunk(2).Select(p => new TilePos(p[0], p[1])).ToList();
        Require(route.All(game.Map.Contains), "The army's route in the save game is invalid.");
        return new Invasion { KingdomId = data.KingdomId, Size = data.Size, State = data.State, StartsTick = data.StartsTick, Route = route, AttackTicks = data.AttackTicks, SiegeTicks = data.SiegeTicks, IsPunishment = data.IsPunishment };
    }

    private static CaravanData PackCaravan(Caravan c) => new(
        c.Id, c.Plan.NeighborId, c.Plan.Carriers, PackGoods(c.Plan.Load), PackGoods(c.Plan.Purchases), c.Plan.Gold, c.Plan.IsGift, c.Plan.EscortId,
        c.State, c.WaitTicks, PackStock(c.Cargo), PackStock(c.Provisions), c.Route.SelectMany(t => new[] { t.X, t.Y }).ToArray(),
        c.AmbushStep, c.AmbushSize, PackStock(c.Stolen));

    private static Caravan UnpackCaravan(GameState game, CaravanData data)
    {
        bool isValid = data.Id > 0 && data.Id < game.NextStructureId && game.FindNeighbor(data.NeighborId) is not null
            && data.Carriers is >= 1 and <= Caravan.MaxCarriers && data.Gold >= 0 && Enum.IsDefined(data.State) && data.WaitTicks >= 0
            && AreGoods(data.Load) && AreGoods(data.Purchases)
            && data.Route is { Length: > 0 } && data.Route.Length % 2 == 0
            && data.AmbushStep >= 0 && data.AmbushStep < data.Route.Length / 2 && data.AmbushSize >= 0 && data.EscortId >= 0;
        Require(isValid, "A caravan in the save game is invalid.");
        List<TilePos> route = data.Route!.Chunk(2).Select(p => new TilePos(p[0], p[1])).ToList();
        Require(route.All(game.Map.Contains), "A caravan's route in the save game is invalid.");
        var caravan = new Caravan
        {
            Id = data.Id,
            Plan = new CaravanPlan(data.NeighborId, data.Carriers, UnpackGoods(data.Load!), UnpackGoods(data.Purchases!), data.Gold, data.IsGift, data.EscortId),
            State = data.State,
            WaitTicks = data.WaitTicks,
            Route = route,
            AmbushStep = data.AmbushStep,
            AmbushSize = data.AmbushSize,
        };
        UnpackStock(caravan.Cargo, data.Cargo);
        UnpackStock(caravan.Provisions, data.Provisions);
        UnpackStock(caravan.Stolen, data.Stolen);
        return caravan;

        static bool AreGoods(GoodsData[]? goods) =>
            goods is not null && goods.All(g => IsValid(g) && Merchant.Wares.Contains(g.Resource)) && goods.Select(g => g.Resource).Distinct().Count() == goods.Length;
    }

    private static CampaignData PackCampaign(Campaign c) =>
        new(c.Id, c.NeighborId, c.State, c.WaitTicks, PackStock(c.Provisions), c.Route.SelectMany(t => new[] { t.X, t.Y }).ToArray(), PackStock(c.Cargo));

    private static Campaign UnpackCampaign(GameState game, CampaignData data)
    {
        bool isValid = data.Id > 0 && game.FindNeighbor(data.NeighborId) is not null && Enum.IsDefined(data.State) && data.WaitTicks >= 0
            && data.Route is { Length: > 0 } && data.Route.Length % 2 == 0;
        Require(isValid, "A campaign in the save game is invalid.");
        List<TilePos> route = data.Route!.Chunk(2).Select(p => new TilePos(p[0], p[1])).ToList();
        Require(route.All(game.Map.Contains), "A campaign's route in the save game is invalid.");
        var campaign = new Campaign { Id = data.Id, NeighborId = data.NeighborId, State = data.State, WaitTicks = data.WaitTicks, Route = route };
        UnpackStock(campaign.Provisions, data.Provisions);
        UnpackStock(campaign.Cargo, data.Cargo);
        return campaign;
    }

    private static GoodsData[] PackGoods(IReadOnlyList<Goods> goods) => goods.Where(g => g.Amount > 0).Select(g => new GoodsData(g.Resource, g.Amount)).ToArray();

    private static List<Goods> UnpackGoods(GoodsData[] goods) => goods.Select(g => new Goods(g.Resource, g.Amount)).ToList();

    private static MerchantData? PackMerchant(Merchant? m) =>
        m is null ? null : new(PackResident(m.Person), PackStock(m.Stock), m.LeavesTick, m.IsTrading, m.IsLeaving);

    private static Merchant? UnpackMerchant(WorldMap map, GameDate date, MerchantData? data)
    {
        if (data is null) return null;
        Require(data.Person is { IsLeader: false } && !(data.IsTrading && data.IsLeaving), "The merchant in the save game is invalid.");
        var merchant = new Merchant
        {
            Person = UnpackResident(map, date, data.Person!),
            LeavesTick = data.LeavesTick,
            IsTrading = data.IsTrading,
            IsLeaving = data.IsLeaving,
        };
        UnpackStock(merchant.Stock, data.Stock);
        return merchant;
    }

    private static Resident UnpackResident(WorldMap map, GameDate date, ResidentData data)
    {
        var tile = new TilePos(data.X, data.Y);
        List<TilePos>? steps = UnpackPath(map, tile, data.Path, data.StepElapsed, data.StepDuration);

        bool isValid = !string.IsNullOrWhiteSpace(data.Name)
            && data.Look >= 0
            && data.BornTick <= date.Tick
            && data.Traits is not null && data.Traits.All(Enum.IsDefined)
            && new[] { data.Satiety, data.Warmth, data.Health, data.Contentment }.All(n => n is >= 0 and <= Resident.MaxNeed)
            && data.Charisma is >= 1 and <= MaxCharisma
            && data.Leadership is >= 1 and <= MaxLeadership
            && data.Administration is >= 1 and <= MaxAdministration
            && data.SickTicks >= 0 && !(data.IsChild && (data.IsLeader || data.Soldier != SoldierKind.None || data.SquadId != 0 || data.CaravanId != 0))
            && Enum.IsDefined(data.Weapon)
            && Enum.IsDefined(data.Soldier)
            && (data.KilledBy is null || Enum.IsDefined(data.KilledBy.Value))
            && data.Training >= 0 && data.Training <= (data.Soldier == SoldierKind.None ? 0 : Barracks.TrainingTicks)
            && Enum.IsDefined(data.Activity)
            && data.WaitTicks >= 0
            && data.ToolUses is >= 0 and <= Work.UsesPerTool
            && data.ClothesTicks is >= 0 and <= Work.ClothesDuration
            && data.AttackCooldown >= 0
            && steps is not null
            && (data.Task is null || (Enum.IsDefined(data.Task.Kind) && map.Contains(data.Task.X, data.Task.Y)))
            && (data.Carrying is null || (Enum.IsDefined(data.Carrying.Resource) && data.Carrying.Amount > 0));
        Require(isValid, "A resident in the save game is invalid.");

        return new Resident
        {
            Id = data.Id,
            Name = data.Name!,
            IsFemale = data.IsFemale,
            ToolUses = data.ToolUses,
            IsPaid = data.IsPaid,
            ClothesTicks = data.ClothesTicks,
            HasSaltedFood = data.HasSaltedFood,
            IsWounded = data.IsWounded,
            TargetId = data.TargetId,
            AttackCooldown = data.AttackCooldown,
            IsLeader = data.IsLeader,
            Look = data.Look,
            BornTick = data.BornTick,
            Charisma = data.Charisma,
            Leadership = data.Leadership,
            Administration = data.Administration,
            IsChild = data.IsChild,
            MotherId = data.MotherId,
            FatherId = data.FatherId,
            SpouseId = data.SpouseId,
            IsOfRulingFamily = data.IsOfRulingFamily,
            SickTicks = data.SickTicks,
            ImmuneUntilTick = data.ImmuneUntilTick,
            SquadId = data.SquadId,
            CaravanId = data.CaravanId,
            IsEscort = data.IsEscort,
            CampaignId = data.CampaignId,
            LevyOf = data.LevyOf,
            Post = new TilePos(data.PostX, data.PostY),
            Weapon = data.Weapon,
            Soldier = data.Soldier,
            Training = data.Training,
            KilledBy = data.KilledBy,
            Traits = data.Traits!,
            Satiety = data.Satiety,
            Warmth = data.Warmth,
            Health = data.Health,
            Contentment = data.Contentment,
            Activity = data.Activity,
            WaitTicks = data.WaitTicks,
            Tile = tile,
            Path = new Queue<TilePos>(steps!),
            StepElapsed = data.StepElapsed,
            StepDuration = data.StepDuration,
            EmployerId = data.EmployerId,
            Task = data.Task is { } task ? new WorkTask(task.Kind, task.StructureId, new TilePos(task.X, task.Y)) : default,
            Carrying = data.Carrying is { } goods ? new Goods(goods.Resource, goods.Amount) : null,
        };
    }

    private static RulerData PackRuler(Ruler ruler) => new(ruler.Name, ruler.IsFemale, ruler.BornTick, ruler.Heir is { } heir ? PackRuler(heir) : null);

    private static Ruler UnpackRuler(RulerData data)
    {
        Require(!string.IsNullOrWhiteSpace(data.Name), "A foreign kingdom in the save game is invalid.");
        return new Ruler { Name = data.Name!, IsFemale = data.IsFemale, BornTick = data.BornTick, Heir = data.Heir is { } heir ? UnpackRuler(heir) : null };
    }

    private static string PackTiles(WorldMap map)
    {
        var tiles = new byte[map.Width * map.Height];
        for (int y = 0; y < map.Height; y++)
        {
            for (int x = 0; x < map.Width; x++)
            {
                tiles[y * map.Width + x] = (byte)((byte)map.GetTerrain(x, y)
                    | ((byte)map.GetDeposit(new TilePos(x, y)) << DepositShift)
                    | (map.HasTree(x, y) ? TreeFlag : 0));
            }
        }
        return Zip(tiles);
    }

    private static string PackBiomes(WorldMap map)
    {
        var biomes = new byte[map.Width * map.Height];
        for (int i = 0; i < biomes.Length; i++) biomes[i] = (byte)map.GetBiome(new TilePos(i % map.Width, i / map.Width));
        return Zip(biomes);
    }

    private static string Zip(byte[] tiles)
    {
        using var buffer = new MemoryStream();
        using (var zip = new GZipStream(buffer, CompressionLevel.Fastest)) zip.Write(tiles);
        return Convert.ToBase64String(buffer.ToArray());
    }

    private static byte[] Unzip(string? text, int size)
    {
        Require(text is not null, "The map in the save game is incomplete.");
        var tiles = new byte[size];
        using var zip = new GZipStream(new MemoryStream(Convert.FromBase64String(text!)), CompressionMode.Decompress);
        zip.ReadExactly(tiles);
        Require(zip.ReadByte() == -1, "The map in the save game has the wrong size.");
        return tiles;
    }

    private static WorldMap UnpackMap(MapData data, int version)
    {
        Require(
            data.Width > 0 && data.Height > 0 && (long)data.Width * data.Height <= MaxTiles,
            "The map in the save game is invalid.");

        byte[] tiles = Unzip(data.Tiles, data.Width * data.Height);
        byte[] biomes = version < 12 ? new byte[tiles.Length] : Unzip(data.Biomes, tiles.Length);

        var map = new WorldMap(data.Width, data.Height, data.Seed) { Start = new TilePos(data.StartX, data.StartY) };
        Require(map.Contains(map.Start), "The starting area in the save game is invalid.");

        for (int i = 0; i < tiles.Length; i++)
        {
            var terrain = (Terrain)(tiles[i] & TerrainMask);
            var deposit = (Deposit)((tiles[i] >> DepositShift) & DepositMask);
            Require(Enum.IsDefined(terrain) && Enum.IsDefined(deposit) && Enum.IsDefined((Biome)biomes[i]), "The map in the save game contains unknown terrain.");
            map.SetBiome(new TilePos(i % data.Width, i / data.Width), (Biome)biomes[i]);
            map.SetTerrain(i % data.Width, i / data.Width, terrain);
            map.SetTree(i % data.Width, i / data.Width, (tiles[i] & TreeFlag) != 0);
            map.SetDeposit(new TilePos(i % data.Width, i / data.Width), deposit);
        }
        return map;
    }
}
