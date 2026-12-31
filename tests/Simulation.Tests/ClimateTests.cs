using Crownless.Simulation.Economy;
using Crownless.Simulation.People;
using Crownless.Simulation.Saving;
using Crownless.Simulation.Time;
using Crownless.Simulation.World;
using Xunit;

namespace Crownless.Simulation.Tests;

/// <summary>Starting in the snow or in the desert.</summary>
public class ClimateTests
{
    [Theory]
    [InlineData(Biome.Snow)]
    [InlineData(Biome.Desert)]
    public void EveryWorldHasRoomForAStartInEveryClimate(Biome home)
    {
        Parallel.For(1, 13, seed =>
        {
            GameState game = GameState.NewGame(seed, home);
            Assert.Equal(home, game.Climate);
            Assert.True(game.Neighbors.Count >= 4, $"Seed {seed}: {game.Neighbors.Count} neighbours");
            Assert.Equal(4, game.Residents.Count);
            // Stone and iron are guaranteed near every start.
            foreach (Deposit kind in new[] { Deposit.Stone, Deposit.Iron })
            {
                Assert.Contains(from y in Enumerable.Range(-40, 81) from x in Enumerable.Range(-40, 81) select new TilePos(game.Map.Start.X + x, game.Map.Start.Y + y),
                    t => game.Map.Contains(t) && game.Map.GetDeposit(t) == kind);
            }
            Assert.Equal(home, SaveSerializer.Deserialize(SaveSerializer.Serialize(game)).Climate);
        });
    }

    [Theory]
    [InlineData(Biome.Grassland, 40, 10, true)]
    [InlineData(Biome.Snow, 56, 6, true)]
    [InlineData(Biome.Desert, 0, 4, false)]
    public void ClimateDecidesOnHeatingAndHarvest(Biome home, int coal, int grain, bool needsFire)
    {
        GameState game = GameState.NewGame(3, home);
        Assert.Equal(coal, Provisions.CoalForWinter(game));
        Assert.Equal(needsFire, Climate.NeedsWinterFire(home));
        Structure farm = Player.BuildFinished(game, StructureKind.Farmhouse);
        game.Map.SetBiome(farm.Position, home);
        Assert.Equal(grain, game.GetGrainPerField(farm));
        Player.BuildFinished(game, StructureKind.Well);
        Assert.Equal(home == Biome.Desert ? 6 : grain, game.GetGrainPerField(farm));
    }

    [Theory]
    [InlineData(Biome.Snow, TaskKind.Hunt, Resource.Clothes)]
    [InlineData(Biome.Desert, TaskKind.BreakStone, Resource.Salt)]
    public void TheWildernessOffersWhatOthersHaveToBuy(Biome biome, TaskKind task, Resource extra)
    {
        GameState game = GameState.NewGame(3, biome);
        TilePos place = game.Map.Start with { X = game.Map.Start.X + 5 };
        for (int i = 0; i < 200; i++)
        {
            game.Map.SetDeposit(place, Deposit.Stone);
            TilePos target = task == TaskKind.Hunt ? FindAnimal(game) : place;
            game.Map.SetBiome(target, biome);
            Work.Complete(game, new Resident { Id = 99, Name = "Test", Task = new WorkTask(task, 0, target) });
        }
        Assert.InRange(game.Stock[extra], 10, 70);

        static TilePos FindAnimal(GameState game) => (from y in Enumerable.Range(0, game.Map.Height) from x in Enumerable.Range(0, game.Map.Width) select new TilePos(x, y))
            .First(t => game.Wildlife.CountAnimals(game.Wildlife.RegionOf(t)) >= 1);
    }

    [Fact]
    public void NobodyFreezesInTheDesertWithoutCoal()
    {
        GameState game = GameState.NewGame(5, Biome.Desert);
        game.HasDisasters = false;
        game.Stock[Resource.Bread] = 10_000;
        for (int i = 0; i < GameDate.TicksPerYear; i++)
        {
            game.Advance();
            Assert.True(game.FireBurns);
            Assert.All(game.Residents, r => Assert.True(r.Warmth > 35));
        }
        Assert.DoesNotContain(game.TakeNews(), n => n is ResidentDied);
    }
}
