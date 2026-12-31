using Crownless.Simulation.Economy;
using Crownless.Simulation.People;
using Crownless.Simulation.Recruiting;
using Crownless.Simulation.Saving;
using Crownless.Simulation.Time;
using Crownless.Simulation.World;
using Xunit;
using Xunit.Abstractions;

namespace Crownless.Simulation.Tests;

public class RecruitingTests(ITestOutputHelper output)
{
    /// <summary>The goal of version 0.1: grow to at least ten residents in the first year.</summary>
    [Theory]
    [InlineData(42)]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(1337)]
    [InlineData(99)]
    [InlineData(2)]
    public void VillageGrowsToTenInTheFirstYear(int seed)
    {
        GameState game = GameState.NewGame(seed);
        new Player(game, Player.GrowingPlan) { Recruits = true }.Play(GameDate.TicksPerYear);
        IReadOnlyList<News> news = game.TakeNews();
        output.WriteLine($"Seed {seed}: {game.Residents.Count} residents, reputation {game.Reputation:F0}, food {game.Stock.Food}, "
            + $"{news.Count(n => n is StrangerArrived)} came, {news.Count(n => n is ResidentLeft)} left, "
            + $"{news.Count(n => n is PromiseEnded { WasKept: true })} kept, {news.Count(n => n is PromiseEnded { WasKept: false })} broken, "
            + $"Dead: {string.Join(", ", news.OfType<ResidentDied>())}");
        Assert.True(game.Residents.Count >= 10, $"Only {game.Residents.Count}.");
        Assert.NotNull(game.Leader);
        Assert.Equal(game.People.Count(), game.People.Select(p => p.Id).Distinct().Count());
        Assert.Equal(game.People.Count(), game.People.Select(p => p.Name).Distinct().Count());
    }

    [Fact]
    public void FirstStrangerComesOnTheSecondDayAndLeavesEventually()
    {
        GameState game = GameState.NewGame(42);
        Advance(game, GameDate.TicksPerDay);
        Stranger stranger = Assert.Single(game.Strangers);
        Assert.Single(game.TakeNews().OfType<StrangerArrived>());
        Assert.DoesNotContain(stranger.Person, game.Residents);

        Advance(game, GameDate.TicksPerDay * 20);
        Assert.DoesNotContain(stranger, game.Strangers);
        Assert.Equal(4, game.Residents.Count);
    }

    [Fact]
    public void LeaderWalksWhereHeIsSentWithoutJumping()
    {
        GameState game = GameState.NewGame(42);
        Resident leader = game.Leader!;
        var first = new TilePos(game.Map.Start.X + 7, game.Map.Start.Y);
        var second = new TilePos(game.Map.Start.X - 8, game.Map.Start.Y);
        Assert.Equal(OrderResult.Ok, game.SendLeader(first));
        Advance(game, 7);
        TilePos? step = leader.NextTile;
        int elapsed = leader.StepElapsed;
        Assert.Equal(OrderResult.Ok, game.SendLeader(second));
        Assert.Equal((step, elapsed), (leader.NextTile, leader.StepElapsed));

        for (int i = 0; i < 300 && leader.Activity != Activity.AwaitingOrder; i++) game.Advance();
        Assert.Equal(second, leader.Tile);
        Advance(game, 300);
        Assert.NotEqual(Activity.AwaitingOrder, leader.Activity);
    }

    [Fact]
    public void LeaderCannotReachWaterButGoesToDoors()
    {
        GameState game = GameState.NewGame(42);
        Assert.Equal(OrderResult.Unreachable, game.SendLeader(new(0, 0)));
        Assert.Equal(OrderResult.Unreachable, game.SendLeader(new(-5, 3)));
        Assert.Equal(Activity.Idle, game.Leader!.Activity);
        Assert.Equal(OrderResult.Ok, game.SendLeader(game.Map.Structures[1].Position));
        Assert.Contains(game.Leader.Destination, game.Map.Structures[1].AccessTiles);
    }

    [Fact]
    public void HungryLeaderTakesProvisionsAndColdLeaderWarmsUpFirst()
    {
        GameState game = GameState.NewGame(42);
        int food = game.Stock.Food;
        game.Leader!.Satiety = 10;
        game.SendLeader(game.Map.Start with { X = game.Map.Start.X + 5 });
        Assert.Equal((food - 1, 60f), (game.Stock.Food, game.Leader.Satiety));

        game.Leader.Warmth = 10;
        Assert.Equal(OrderResult.TooCold, game.SendLeader(game.Map.Start with { X = game.Map.Start.X + 5 }));
        Advance(game, 60);
        Assert.Contains(game.Leader.Activity, new[] { Activity.GoingToFire, Activity.Warming });
    }

    [Fact]
    public void AcceptedStrangerBecomesAResident()
    {
        (GameState game, Stranger stranger) = StartTalk();
        Assert.False(stranger.IsWishKnown);
        Assert.Throws<InvalidOperationException>(() => game.MakeOffer(Offer.Wish));
        game.AskForWish();
        Assert.True(stranger.IsWishKnown);
        Assert.Equal(OfferResult.Accepted, OfferUntil(game, OfferResult.Accepted));
        Assert.NotEqual(Activity.Talking, game.Leader!.Activity);
        Assert.Contains(stranger.Person, game.Residents);
        Assert.Empty(game.Strangers);
        Assert.False(game.IsTalking);
        Assert.Throws<InvalidOperationException>(() => game.AskForWish());
    }

    [Fact]
    public void StrangerLeavesAfterTwoFailedOffers()
    {
        (GameState game, Stranger stranger) = StartTalk();
        game.Reputation = 0;
        Assert.Equal(OfferResult.Left, OfferUntil(game, OfferResult.Left));
        Assert.True(stranger.IsLeaving);
        Assert.Equal(OrderResult.Refused, game.TalkTo(stranger));
        Advance(game, GameDate.TicksPerDay * 2);
        Assert.DoesNotContain(stranger, game.Strangers);
    }

    [Fact]
    public void ChanceDependsOnWishMealReputationAndFailures()
    {
        (GameState game, Stranger stranger) = StartTalk(Wish.Warmth);
        int invitation = game.GetChance(stranger, Offer.Invitation);
        int promise = game.GetChance(stranger, Offer.Wish);
        game.Stock[Resource.Coal] = 200;
        int met = game.GetChance(stranger, Offer.Wish);
        Assert.True(invitation < promise && promise < met);

        int food = game.Stock.Food;
        Assert.True(game.TryShareMeal());
        Assert.False(game.TryShareMeal());
        Assert.Equal(food - 1, game.Stock.Food);
        Assert.Equal(invitation + 10, game.GetChance(stranger, Offer.Invitation));
        game.Reputation = 100;
        Assert.True(game.GetChance(stranger, Offer.Invitation) > invitation + 30);
        stranger.FailedOffers = 1;
        Assert.True(game.GetChance(stranger, Offer.Wish) <= 95);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PromisesAreKeptOrBroken(bool isKept)
    {
        (GameState game, Stranger stranger) = StartTalk(Wish.Warmth);
        game.AskForWish();
        OfferUntil(game, OfferResult.Accepted);
        Promise promise = Assert.Single(game.Promises);
        Assert.Equal((stranger.Id, Wish.Warmth, 9000), (promise.ResidentId, promise.Wish, promise.DueTick));

        game.Reputation = 50;
        game.TakeNews();
        if (isKept) game.Stock[Resource.Coal] = 200;
        else game.Stock[Resource.Bread] = 1000;
        while (game.Promises.Count > 0) game.Advance();

        PromiseEnded end = Assert.Single(game.TakeNews().OfType<PromiseEnded>());
        Assert.Equal(isKept, end.WasKept);
        if (isKept) Assert.True(game.Date.Tick < 2000 && game.Reputation > 54);
        else Assert.True(game.Date.Tick == 9000 && game.Reputation < 50);
    }

    [Theory]
    [InlineData(0, 9000)]
    [InlineData(5999, 9000)]
    [InlineData(6000, 9000)]
    [InlineData(6001, 9001)]
    [InlineData(9500, 12500)]
    [InlineData(12000, 21000)]
    public void PromisesLastUntilWinterButAtLeastTenDays(long tick, long due) =>
        Assert.Equal(due, Promises.GetDueTick(new GameDate(tick)));

    [Fact]
    public void UnhappyResidentsLeaveButTheLeaderStays()
    {
        GameState game = GameState.NewGame(42);
        for (int day = 0; day < 15; day++)
        {
            foreach (Resident r in game.Residents) r.Contentment = 0;
            Advance(game, GameDate.TicksPerDay);
        }
        Assert.True(Assert.Single(game.Residents).IsLeader);
        Assert.Equal(3, game.TakeNews().Count(n => n is ResidentLeft));
    }

    [Fact]
    public void ConversationSurvivesSaving()
    {
        (GameState game, Stranger stranger) = StartTalk(Wish.Work);
        game.AskForWish();
        game.OpenPromises.Add(new Promise(2, Wish.Home, 9000));
        string saved = SaveSerializer.Serialize(game);
        GameState loaded = SaveSerializer.Deserialize(saved);
        Assert.True(loaded.IsTalking);
        Assert.Equal((stranger.Id, Wish.Work, true), (loaded.TalkPartner!.Id, loaded.TalkPartner.Wish, loaded.TalkPartner.IsWishKnown));
        Assert.Equal(game.Promises, loaded.Promises);
        for (int i = 0; i < 3000; i++)
        {
            game.Advance();
            loaded.Advance();
        }
        Assert.Equal(SaveSerializer.Serialize(game), SaveSerializer.Serialize(loaded));
    }

    /// <summary>Puts a stranger with a known wish nearby and makes the leader walk there.</summary>
    private static (GameState Game, Stranger Stranger) StartTalk(Wish wish = Wish.Home)
    {
        GameState game = GameState.NewGame(42);
        var tile = new TilePos(game.Map.Start.X + 9, game.Map.Start.Y + 4);
        var stranger = new Stranger
        {
            Person = StartingVillage.CreatePerson(game, tile), Wish = wish, Camp = tile, LeavesTick = 100_000,
        };
        game.AddStranger(stranger);
        Assert.Equal(OrderResult.Ok, game.TalkTo(stranger));
        for (int i = 0; i < 200 && !game.IsTalking; i++) game.Advance();
        Assert.True(game.IsTalking);
        Assert.Equal(1, Math.Max(Math.Abs(game.Leader!.Tile.X - stranger.Person.Tile.X), Math.Abs(game.Leader.Tile.Y - stranger.Person.Tile.Y)));
        return (game, stranger);
    }

    // Repeats the offer with fresh patience until the desired result occurs.
    private static OfferResult OfferUntil(GameState game, OfferResult wanted)
    {
        Stranger stranger = game.TalkPartner!;
        while (true)
        {
            Offer offer = stranger.IsWishKnown ? Offer.Wish : Offer.Invitation;
            stranger.FailedOffers = wanted == OfferResult.Left ? 1 : 0;
            ulong before = game.Random.State;
            int roll = new GameRandom(before).Next(100);
            bool succeeds = roll < game.GetChance(stranger, offer);
            if (succeeds == (wanted == OfferResult.Accepted)) return game.MakeOffer(offer);
            game.Random.Next(100);
        }
    }

    private static void Advance(GameState game, int ticks)
    {
        for (int i = 0; i < ticks; i++) game.Advance();
    }
}
