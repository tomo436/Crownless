using System.Text.Json.Nodes;
using Crownless.Simulation.Combat;
using Crownless.Simulation.Disasters;
using Crownless.Simulation.Economy;
using Crownless.Simulation.People;
using Crownless.Simulation.Saving;
using Crownless.Simulation.Time;
using Crownless.Simulation.World;
using Xunit;

namespace Crownless.Simulation.Tests;

/// <summary>Buildings for large towns: townhouses, wool and clothing, chapels, watchtowers and walls.</summary>
public class TownTests
{
    private static GameState NewGame()
    {
        GameState game = TestWorld.NewGameWithPlain();
        game.HasDisasters = false;
        game.Stock[Resource.Bread] = game.Stock[Resource.Coal] = 10_000;
        return game;
    }

    private static void Run(GameState game, int ticks)
    {
        for (int i = 0; i < ticks; i++) game.Advance();
    }

    [Fact]
    public void TownhousesHoldTwiceAsManyAndDoNotBurn()
    {
        GameState game = NewGame();
        int before = game.Housing;
        Structure house = Player.BuildFinished(game, StructureKind.Townhouse);
        Assert.Equal(before + 8, game.Housing);
        Assert.False(FireBehavior.CanBurn(game, house));
        Assert.True(FireBehavior.CanBurn(game, game.Map.Structures.First(s => s.Kind == StructureKind.Hut)));
    }

    [Fact]
    public void WoolBecomesClothingButNobodyShearsInWinter()
    {
        GameState game = NewGame();
        Structure pasture = Player.BuildFinished(game, StructureKind.Pasture);
        Player.BuildFinished(game, StructureKind.Weaver);
        Run(game, 10 * GameDate.TicksPerDay);
        Assert.True(game.Stock[Resource.Clothes] >= 3, $"{game.Stock[Resource.Clothes]} clothes, {game.Stock[Resource.Wool]} wool");

        while (game.Date.Season != Season.Winter) game.Advance();
        Assert.False(Work.HasWork(game, pasture));
        // Whoever has started finishes and brings the wool home.
        Run(game, GameDate.TicksPerDay);
        Assert.DoesNotContain(game.Residents, r => r.Task.Kind == TaskKind.Shear);
    }

    [Fact]
    public void AChapelMakesPeopleMoreContentWhileThereAreSeats()
    {
        float WithChapels(int chapels, int residents)
        {
            GameState game = NewGame();
            while (game.Residents.Count < residents) StartingVillage.AddResident(game, game.Map.Start with { Y = game.Map.Start.Y + 2 });
            for (int i = 0; i < chapels; i++) Player.BuildFinished(game, StructureKind.Chapel);
            Assert.Equal(Math.Min(1f, chapels * GameState.SeatsPerChapel / (float)residents), game.Solace, 3);
            foreach (Resident resident in game.Residents) resident.Contentment = 50;
            Run(game, 1000);
            return game.Residents.Average(r => r.Contentment);
        }
        float none = WithChapels(0, 120), half = WithChapels(1, 120), full = WithChapels(2, 120);
        Assert.InRange(full - none, 7, 11);
        Assert.InRange(half - none, 3, 7);
    }

    [Fact]
    public void AWatchtowerShootsAtRaidersNearby()
    {
        GameState game = NewGame();
        Structure tower = Player.BuildFinished(game, StructureKind.Watchtower);
        Bandit Add(int distance)
        {
            var bandit = new Bandit { Id = game.NextAnimalId++, Look = 0, Tile = new TilePos(tower.Position.X, tower.Position.Y + distance), State = BanditState.Raiding, Health = Bandit.FullHealth };
            game.AddBandit(bandit);
            return bandit;
        }
        void Watch()
        {
            WatchtowerBehavior.Shoot(game, tower);
        }
        Watch();
        Assert.Empty(game.TakeBlows());

        Bandit far = Add(GameState.WatchtowerRange + 3), near = Add(GameState.WatchtowerRange);
        Watch();
        Assert.True(near.Health < near.MaxHealth);
        Assert.Equal(far.MaxHealth, far.Health);
        Assert.Equal(near.Tile, Assert.Single(game.TakeBlows()).To);

        // Nobody shoots from a construction site or if everyone is lying ill.
        foreach (Resident resident in game.Residents) resident.SickTicks = 1000;
        Watch();
        Assert.Empty(game.TakeBlows());
    }

    [Fact]
    public void WallsStandSideBySideButAlwaysLeaveAGate()
    {
        GameState game = NewGame();
        game.Stock[Resource.Stone] = 1000;
        TilePos corner = FindFreeSquare(game, 14);
        // A square ring of 6 by 6 wall pieces around free ground.
        var ring = new List<TilePos>();
        for (int i = 0; i < 6; i++)
        {
            foreach (TilePos piece in new[] { new TilePos(i, 0), new(i, 5), new(0, i), new(5, i) })
            {
                if (!ring.Contains(piece)) ring.Add(piece);
            }
        }
        // The last gap has to be in the middle of a side, because a corner alone is no way in.
        ring.Remove(new TilePos(2, 0));
        ring.Add(new TilePos(2, 0));
        var inside = new TilePos(corner.X + 5, corner.Y + 5);
        game.Residents[1].Tile = inside;
        List<PlacementResult> results = ring.Select(p => game.TryBuild(StructureKind.Wall, new TilePos(corner.X + p.X * 2, corner.Y + p.Y * 2))).ToList();
        Assert.All(results.SkipLast(1), r => Assert.Equal(PlacementResult.Ok, r));
        Assert.Equal(PlacementResult.Unreachable, results[^1]);
        Assert.NotNull(game.Pathfinder.FindPath(inside, [game.Map.Start with { Y = game.Map.Start.Y + 2 }]));

        // All pieces get built although some stand in front of others.
        game.Residents[1].Tile = game.Map.Start with { Y = game.Map.Start.Y + 2 };
        for (int i = 0; i < 20 * GameDate.TicksPerDay && game.Map.Structures.Any(s => !s.IsBuilt); i++) game.Advance();
        Assert.DoesNotContain(game.Map.Structures, s => !s.IsBuilt);
    }

    [Fact]
    public void LargeTownsStoreMoreWood()
    {
        GameState game = NewGame();
        Structure hut = Player.BuildFinished(game, StructureKind.Woodcutter);
        game.Stock[Resource.Wood] = 200;
        Assert.False(Work.HasWork(game, hut));
        while (game.Residents.Count < 150) StartingVillage.AddResident(game, game.Map.Start with { Y = game.Map.Start.Y + 2 });
        Assert.True(Work.HasWork(game, hut));
    }

    [Fact]
    public void OldSaveGamesHaveNoWool()
    {
        GameState game = NewGame();
        JsonNode old = JsonNode.Parse(SaveSerializer.Serialize(game))!;
        old["Version"] = 27;
        JsonArray stock = old["Village"]!["Stock"]!.AsArray();
        stock.RemoveAt(stock.Count - 1);
        GameState loaded = SaveSerializer.Deserialize(old.ToJsonString());
        Assert.Equal((10_000, 0), (loaded.Stock[Resource.Bread], loaded.Stock[Resource.Wool]));
    }

    /// <summary>The nearest free ground, leaving some distance to the village.</summary>
    private static TilePos FindFreeSquare(GameState game, int size)
    {
        IEnumerable<TilePos> corners =
            from distance in Enumerable.Range(10, 60)
            from dy in Enumerable.Range(-distance, 2 * distance + 1)
            from dx in Enumerable.Range(-distance, 2 * distance + 1)
            where Math.Max(Math.Abs(dx), Math.Abs(dy)) == distance
            select new TilePos(game.Map.Start.X + dx, game.Map.Start.Y + dy);
        foreach (TilePos corner in corners)
        {
            // Trees would not be cut off if they are gone.
            var tiles = Enumerable.Range(0, size * size).Select(i => new TilePos(corner.X + i % size, corner.Y + i / size)).ToList();
            if (!tiles.All(t => game.Map.IsWalkable(t) && game.IsOnMainland(t) && game.Map.GetDeposit(t) == Deposit.None && game.Map.GetTerrain(t.X, t.Y) != Terrain.Field)) continue;
            foreach (TilePos tile in tiles)
            {
                game.Map.SetTree(tile.X, tile.Y, false);
                game.Map.SetTerrain(tile.X, tile.Y, Terrain.Grass);
            }
            return corner;
        }
        throw new InvalidOperationException("No free square.");
    }
}
