using System.Diagnostics;
using Crownless.Simulation.Combat;
using Crownless.Simulation.Economy;
using Crownless.Simulation.People;
using Crownless.Simulation.World;
using Xunit;
using Xunit.Abstractions;

namespace Crownless.Simulation.Tests;

public class PerformanceTests(ITestOutputHelper output)
{
    /// <summary>At 5x the game has 20 ms per tick. The simulation may only use part of that.</summary>
    [Fact]
    public void FiveHundredResidentsAreFastEnough()
    {
        GameState game = GameState.NewGame(42);
        game.Stock[Resource.Bread] = 1_000_000;
        while (game.Residents.Count < 500) StartingVillage.AddResident(game, game.Map.Start with { Y = game.Map.Start.Y + 2 });

        const int ticks = 2000;
        double worst = 0;
        var total = Stopwatch.StartNew();
        for (int i = 0; i < ticks; i++)
        {
            long start = Stopwatch.GetTimestamp();
            game.Advance();
            worst = Math.Max(worst, Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        }
        double average = total.Elapsed.TotalMilliseconds / ticks;

        output.WriteLine($"500 residents: {average:F3} ms per tick, slowest {worst:F1} ms");
        Assert.True(average < 5, $"{average:F2} ms per tick");
    }

    /// <summary>A town for five hundred people with all kinds of workplaces, towers and walls, while bandits are around.</summary>
    [Fact]
    public void ALargeTownRunsSmoothly()
    {
        GameState game = GameState.NewGame(42);
        (StructureKind Kind, int Count)[] town =
        [
            (StructureKind.Farmhouse, 12), (StructureKind.Townhouse, 62), (StructureKind.Bakery, 8), (StructureKind.Woodcutter, 12), (StructureKind.CharcoalKiln, 10),
            (StructureKind.Workshop, 4), (StructureKind.Pasture, 6), (StructureKind.Weaver, 4), (StructureKind.Smithy, 3), (StructureKind.Chapel, 6), (StructureKind.Healer, 3),
            (StructureKind.Well, 6), (StructureKind.Storage, 5), (StructureKind.Watchtower, 6), (StructureKind.HunterLodge, 6),
        ];
        foreach ((StructureKind kind, int count) in town)
        {
            for (int i = 0; i < count; i++) Player.BuildFinished(game, kind);
        }
        while (game.Residents.Count < 500) StartingVillage.AddResident(game, game.Map.Start with { Y = game.Map.Start.Y + 2 });
        game.Stock[Resource.Bread] = game.Stock[Resource.Coal] = 1_000_000;
        game.Stock[Resource.Wood] = 100;

        const int ticks = 3000;
        var times = new List<double>();
        for (int i = 0; i < ticks; i++)
        {
            long start = Stopwatch.GetTimestamp();
            game.Advance();
            times.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        }
        times.Sort();
        output.WriteLine($"Town with {game.Residents.Count} residents and {game.Map.Structures.Count} buildings: {times.Average():F2} ms per tick, 95 % below {times[times.Count * 95 / 100]:F1} ms, slowest {times[^1]:F1} ms");
        Assert.True(times.Average() < 8, $"{times.Average():F2} ms per tick");
    }

    /// <summary>Everyone searches a long path at the same time. That must not make the game stutter.</summary>
    [Fact]
    public void FiveHundredFightersMarchSmoothly()
    {
        GameState game = GameState.NewGame(42);
        game.Stock[Resource.Bread] = 1_000_000;
        while (game.Residents.Count < 500) StartingVillage.AddResident(game, game.Map.Start with { Y = game.Map.Start.Y + 2 });
        BanditBehavior.PitchCamp(game);
        game.CallMilitia();
        for (int i = 0; i < 300; i++) game.Advance();
        foreach (Squad squad in game.Squads) game.AttackCamp(squad);

        const int ticks = 1500;
        var times = new List<double>();
        for (int i = 0; i < ticks && game.Camp is not null; i++)
        {
            long start = Stopwatch.GetTimestamp();
            game.Advance();
            times.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        }
        times.Sort();
        double slow = times[times.Count * 95 / 100];
        output.WriteLine($"March over {times.Count} ticks: {times.Average():F2} ms per tick, 95 % below {slow:F1} ms, slowest {times[^1]:F1} ms, camp {(game.Camp is null ? "destroyed" : "standing")}");
        Assert.True(times.Average() < 10, $"{times.Average():F2} ms per tick");
        Assert.Null(game.Camp);
    }

    /// <summary>Almost a hundred people attack the largest possible village.</summary>
    [Fact]
    public void LargeBattleRunsSmoothly()
    {
        GameState game = GameState.NewGame(42);
        while (game.Residents.Count < 100) StartingVillage.AddResident(game, game.Map.Start with { Y = game.Map.Start.Y + 2 });
        game.Stock[Resource.Bread] = 1_000_000;
        game.CallMilitia();
        Neighbors.Neighbor target = game.Neighbors.MinBy(n => (game.GetTravelDays(n), n.Id))!;
        game.SendCampaign(target, game.Squads.Select(s => s.Id).ToArray());
        Campaign campaign = game.Campaigns[0];
        for (int i = 0; i < 6000 && campaign.State != CampaignState.Camping; i++) game.Advance();
        target.Residents = Neighbors.Neighbor.MaxResidents;
        target.Stock[Resource.Swords] = target.Stock[Resource.Bows] = 8;

        var times = new List<double>();
        long start = Stopwatch.GetTimestamp();
        Assert.Equal(OrderResult.Ok, game.AttackVillage(campaign));
        double order = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        while (target.Battle is { IsWon: false } && times.Count < 2000)
        {
            start = Stopwatch.GetTimestamp();
            game.Advance();
            times.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        }
        output.WriteLine($"Battle over {times.Count} ticks: order {order:F1} ms, {times.Average():F2} ms per tick, slowest {times.Max():F1} ms");
        Assert.True(target.Battle is { IsWon: true });
        Assert.True(times.Average() < 10, $"{times.Average():F2} ms per tick");
    }

    /// <summary>A large village sends out many caravans at once, year after year. The departure must not stutter either.</summary>
    [Fact]
    public void ManyCaravansTravelSmoothly()
    {
        GameState game = GameState.NewGame(42);
        while (game.Residents.Count < 200) StartingVillage.AddResident(game, game.Map.Start with { Y = game.Map.Start.Y + 2 });
        for (int i = 0; i < 8; i++) Player.BuildFinished(game, StructureKind.TradingPost);
        game.Stock[Resource.Bread] = game.Stock[Resource.Coal] = game.Stock[Resource.Wood] = 1_000_000;

        var times = new List<double>();
        int trips = 0;
        for (int i = 0; i < 30 * Time.GameDate.TicksPerDay; i++)
        {
            foreach (Structure post in game.Map.Structures.Where(s => s.Kind == StructureKind.TradingPost && game.FindCaravan(s.Id) is null).ToList())
            {
                Neighbors.Neighbor target = game.Neighbors[trips % game.Neighbors.Count];
                if (game.SendCaravan(post, new Trade.CaravanPlan(target.Id, 3, [new Goods(Resource.Wood, 90)], [])) == Trade.CaravanProblem.None) trips++;
            }
            long start = Stopwatch.GetTimestamp();
            game.Advance();
            times.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        }
        times.Sort();
        output.WriteLine($"{trips} caravans: {times.Average():F2} ms per tick, 99 % below {times[times.Count * 99 / 100]:F1} ms, slowest {times[^1]:F1} ms");
        Assert.True(trips >= 16, $"{trips} caravans");
        Assert.True(times.Average() < 5, $"{times.Average():F2} ms per tick");
        Assert.True(times[^1] < 100, $"{times[^1]:F0} ms in the slowest tick");
    }

    /// <summary>A hundred people march out and back together. Neither the departure nor the camp may stutter.</summary>
    [Fact]
    public void LargeCampaignMarchesSmoothly()
    {
        GameState game = GameState.NewGame(42);
        while (game.Residents.Count < 100) StartingVillage.AddResident(game, game.Map.Start with { Y = game.Map.Start.Y + 2 });
        game.Stock[Resource.Bread] = game.Stock[Resource.Coal] = 1_000_000;
        game.CallMilitia();
        long start = Stopwatch.GetTimestamp();
        Assert.Equal(Combat.CampaignProblem.None, game.SendCampaign(game.Neighbors[0], game.Squads.Select(s => s.Id).ToArray()));
        double sending = Stopwatch.GetElapsedTime(start).TotalMilliseconds;

        var times = new List<double>();
        while (game.Campaigns.Count > 0 && times.Count < 25 * Time.GameDate.TicksPerDay)
        {
            start = Stopwatch.GetTimestamp();
            game.Advance();
            times.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        }
        times.Sort();
        output.WriteLine($"Campaign over {times.Count} ticks: departure {sending:F0} ms, {times.Average():F2} ms per tick, 99 % below {times[times.Count * 99 / 100]:F1} ms, slowest {times[^1]:F1} ms");
        Assert.Empty(game.Campaigns);
        Assert.True(times.Average() < 5, $"{times.Average():F2} ms per tick");
        Assert.True(sending < 150 && times[^1] < 100, $"Departure {sending:F0} ms, slowest tick {times[^1]:F0} ms");
    }

    /// <summary>The largest army meets a village of two hundred people who are all called to the militia.</summary>
    [Fact]
    public void LargestArmyAtALargeVillageRunsSmoothly()
    {
        GameState game = LargeVillage();
        Neighbors.Neighbor capital = game.Neighbors.MinBy(n => (game.GetTravelDays(n), n.Id))!;
        capital.Residents = 400;
        capital.Stock[Resource.Swords] = capital.Stock[Resource.Bows] = 20;
        var kingdom = new Realms.Kingdom { CapitalId = capital.Id, Color = 0 };
        game.AddKingdom(kingdom);
        int size = InvasionBehavior.GetArmySize(game, kingdom);
        Assert.Equal(50, size);
        // A kingdom without vassals only persists while it puts down a revolt.
        InvasionBehavior.Prepare(game, kingdom, size, isPunishment: true);
        for (int i = 0; i < 20 * Time.GameDate.TicksPerDay && game.Invasion is { State: not Realms.InvasionState.Attacking }; i++) game.Advance();
        Assert.True(game.Invasion is { State: Realms.InvasionState.Attacking });

        List<double> times = Defend(game, () => game.Invasion is { State: Realms.InvasionState.Attacking },
            squad => game.Attack(squad, game.Invaders.First(i => i.State == DefenderState.Standing)));
        Report("Army against 200 residents", times);
        Assert.Null(game.Lord);
    }

    /// <summary>Thirty bandits raid the same large village.</summary>
    [Fact]
    public void LargestRaidRunsSmoothly()
    {
        GameState game = LargeVillage();
        BanditBehavior.PitchCamp(game);
        while (game.Bandits.Count < 31) game.AddBandit(new Bandit { Id = game.NextAnimalId++, Tile = game.Bandits[0].Tile, Look = 0 });
        game.Camp!.NextRaidTick = game.Date.Tick + 1;
        for (int i = 0; i < 5; i++) game.Advance();
        Assert.Equal(30, game.Camp.RaidSize);
        bool IsNear() => game.Bandits.Any(b => b.State == BanditState.Raiding && Fighting.Distance(b.Tile, game.Map.Start) < 30);
        for (int i = 0; i < 6000 && !IsNear(); i++) game.Advance();
        Assert.True(IsNear());

        List<double> times = Defend(game, () => game.Camp is { IsRaiding: true },
            squad => { if (game.Bandits.FirstOrDefault(b => b.State == BanditState.Raiding) is { } thief) game.Attack(squad, thief); });
        Report("Raid on 200 residents", times);
    }

    /// <summary>The fullest world there can be: ten villages, two kingdoms at war, an ally, caravans on the road and a large village of your own.</summary>
    [Fact]
    public void TenVillagesLiveSmoothly()
    {
        GameState game = LargeVillage();
        FillWithVillages(game);
        FormKingdoms(game);
        Structure[] posts = Enumerable.Range(0, 4).Select(_ => Player.BuildFinished(game, StructureKind.TradingPost)).ToArray();
        game.Stock[Resource.Wood] = 1_000_000;

        var times = new List<double>();
        int marching = 0, trips = 0;
        for (int i = 0; i < 30 * Time.GameDate.TicksPerDay; i++)
        {
            foreach (Structure post in posts.Where(p => game.FindCaravan(p.Id) is null))
            {
                Neighbors.Neighbor target = game.Neighbors[trips % game.Neighbors.Count];
                if (game.SendCaravan(post, new Trade.CaravanPlan(target.Id, 3, [new Goods(Resource.Wood, 90)], [])) == Trade.CaravanProblem.None) trips++;
            }
            long start = Stopwatch.GetTimestamp();
            game.Advance();
            times.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
            if (game.Kingdoms.Any(k => k.March is { HasStarted: true })) marching++;
        }
        times.Sort();
        output.WriteLine($"Ten villages, {trips} caravans, armies on the road for {marching} ticks: {times.Average():F2} ms per tick, 99 % below {times[times.Count * 99 / 100]:F1} ms, slowest {times[^1]:F1} ms");
        Assert.True(trips > 0 && marching > 0, $"{trips} caravans, armies on the road for {marching} ticks");
        Assert.True(times.Average() < 5, $"{times.Average():F2} ms per tick");
        Assert.True(times[^1] < 100, $"{times[^1]:F0} ms in the slowest tick");
    }

    private static void FillWithVillages(GameState game)
    {
        const int Houses = Neighbors.Neighbor.MaxResidents / Neighbors.Neighbor.ResidentsPerHouse, Anywhere = 400;
        while (game.Neighbors.Count < Neighbors.SettlerBehavior.MaxVillages)
        {
            TilePos site = game.Neighbors.Select(n => Neighbors.NeighborPlacer.FindSiteNear(game, n, Anywhere)).First(s => s is not null)!.Value;
            Neighbors.NeighborPlacer.Found(game, site, Neighbors.NeighborPlacer.FindPlots(game, site), Houses);
        }
        foreach (Neighbors.Neighbor village in game.Neighbors)
        {
            village.Residents = village.HouseCount * Neighbors.Neighbor.ResidentsPerHouse;
            village.Mood = 70;
            village.Stock[Resource.Grain] = village.Stock[Resource.Bread] = village.Stock[Resource.Coal] = 2000;
        }
    }

    /// <summary>Two kingdoms with three vassals each at war, and an ally among the two villages that remain.</summary>
    private static void FormKingdoms(GameState game)
    {
        foreach (int color in new[] { 0, 1 })
        {
            // The new villages are the largest ones.
            var kingdom = new Realms.Kingdom { CapitalId = game.Neighbors[^(color + 1)].Id, Color = color };
            game.AddKingdom(kingdom);
            foreach (Neighbors.Neighbor vassal in game.Neighbors.Skip(color * Realms.Kingdom.MaxVassals).Take(Realms.Kingdom.MaxVassals)) Realms.KingdomBehavior.Bind(kingdom, vassal);
        }
        Realms.WarBehavior.Declare(game, game.Kingdoms[0], game.Kingdoms[1]);
        Realms.AllianceBehavior.Make(game, game.Neighbors[2 * Realms.Kingdom.MaxVassals]);
    }

    private static GameState LargeVillage()
    {
        GameState game = GameState.NewGame(42);
        while (game.Residents.Count < 200) StartingVillage.AddResident(game, game.Map.Start with { Y = game.Map.Start.Y + 2 });
        game.Stock[Resource.Bread] = game.Stock[Resource.Coal] = 1_000_000;
        game.Stock[Resource.Swords] = game.Stock[Resource.Bows] = 50;
        return game;
    }

    /// <summary>Calls the militia and keeps sending free squads into the fight. The orders count towards the time too.</summary>
    private static List<double> Defend(GameState game, Func<bool> isFighting, Action<Squad> attack)
    {
        var times = new List<double>();
        while (isFighting() && times.Count < 4000)
        {
            long start = Stopwatch.GetTimestamp();
            if (times.Count == 0) game.CallMilitia();
            if (times.Count % 20 == 0)
                foreach (Squad squad in game.Squads.Where(s => s.Order == SquadOrder.Hold && !s.IsRouted).ToList()) attack(squad);
            game.Advance();
            times.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        }
        Assert.False(isFighting());
        return times;
    }

    private void Report(string name, List<double> times)
    {
        double worst = times.Max();
        output.WriteLine($"{name} over {times.Count} ticks: {times.Average():F2} ms per tick, slowest {worst:F1} ms");
        Assert.True(times.Average() < 10 && worst < 100, $"{times.Average():F2} ms per tick, slowest {worst:F0} ms");
    }
}
