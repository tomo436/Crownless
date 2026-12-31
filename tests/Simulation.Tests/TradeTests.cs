using System.Text.Json.Nodes;
using Crownless.Simulation.Combat;
using Crownless.Simulation.Economy;
using Crownless.Simulation.People;
using Crownless.Simulation.Recruiting;
using Crownless.Simulation.Saving;
using Crownless.Simulation.Time;
using Crownless.Simulation.Trade;
using Crownless.Simulation.World;
using Xunit;

namespace Crownless.Simulation.Tests;

public class TradeTests
{
    [Theory]
    [InlineData(0, 24)] // scarce: twice as expensive
    [InlineData(10, 12)] // usual: base price 10 plus margin
    [InlineData(40, 6)] // abundant: half the price
    public void ScarcityChangesThePrice(int stock, int expected) =>
        Assert.InRange(Prices.ToBuy(Resource.Clothes, 1, stock, 10, GameState.StartingReputation), expected - 1, expected);

    [Fact]
    public void ReputationChangesThePriceByTenPercent()
    {
        int At(float reputation) => Prices.ToBuy(Resource.Swords, 10, 1000, 10, reputation);
        Assert.InRange(At(100) / (float)At(50), 0.88f, 0.92f);
        Assert.InRange(At(0) / (float)At(50), 1.08f, 1.12f);
    }

    [Fact]
    public void BuyingAndSellingBackAlwaysLoses()
    {
        foreach (Resource resource in Merchant.Wares)
        {
            foreach (float reputation in new[] { 0f, 50f, 100f })
            {
                foreach (int stock in new[] { 1, 5, 12, 30, 90 })
                {
                    int usual = MerchantBehavior.GetUsualStock(resource);
                    int amount = Math.Min(stock, Prices.GetLot(resource));
                    int cost = Prices.ToBuy(resource, amount, stock, usual, reputation);
                    int income = Enumerable.Range(0, amount).Sum(i => Prices.ToSell(resource, 1, stock - amount + i, usual, reputation));
                    Assert.True(Prices.ToSell(resource, amount, stock - amount, usual, reputation) < cost, $"{resource} {reputation} {stock}");
                    Assert.True(income < cost, $"{resource} {reputation} {stock} single");
                }
            }
        }
    }

    [Fact]
    public void FirstMerchantTradesAtTheFireAndLeaves()
    {
        GameState game = NewGameWithFood();
        List<News> news = [];
        void Run(Func<bool> until, int limit)
        {
            for (int i = 0; i < limit && !until(); i++)
            {
                game.Advance();
                news.AddRange(game.TakeNews());
            }
            Assert.True(until());
        }

        Run(() => game.Merchant is not null, MerchantBehavior.FirstArrivalTick + 1);
        Assert.False(game.TryBuy(Resource.Salt));
        Run(() => game.Merchant!.IsTrading, GameDate.TicksPerDay * 2);
        Assert.Single(news.OfType<MerchantArrived>());
        Assert.True(game.Map.Structures.First(s => s.Kind == StructureKind.Campfire).DistanceTo(game.Merchant!.Person.Tile) <= 1);
        long arrived = game.Date.Tick;
        Run(() => game.Merchant is null, GameDate.TicksPerDay * 5);
        Assert.True(game.Date.Tick - arrived >= 2 * GameDate.TicksPerDay);
        Assert.True(game.NextMerchantTick > game.Date.Tick);
    }

    [Fact]
    public void NoMerchantTravelsInWinter()
    {
        GameState game = NewGameWithFood();
        int days = 0;
        while (game.Date.Year == 1 || game.Date.Season == Season.Spring)
        {
            game.Stock[Resource.Bread] = 500;
            game.Stock[Resource.Coal] = 500;
            game.Advance();
            if (game.Date.Season == Season.Winter && game.Merchant is { IsLeaving: false }) Assert.Fail($"Merchant in winter, tick {game.Date.Tick}");
            if (game.Date.Season != Season.Winter && game.Merchant is { IsTrading: true } && game.Date.Tick % GameDate.TicksPerDay == 0) days++;
        }
        // Several visits of two days each.
        Assert.InRange(days, 5, 20);
    }

    [Fact]
    public void TradingMovesGoodsAndGold()
    {
        GameState game = WithMerchant(out Merchant merchant);
        int goldInAll = game.Stock[Resource.Gold] + merchant.Stock[Resource.Gold];
        merchant.Stock[Resource.Bread] = 40;

        Deal sale = game.GetSale(merchant, Resource.Bread);
        int bread = game.Stock[Resource.Bread];
        Assert.True(game.TrySell(Resource.Bread));
        Assert.Equal((bread - 10, 50, sale.Price), (game.Stock[Resource.Bread], merchant.Stock[Resource.Bread], game.Stock[Resource.Gold]));
        Assert.True(game.GetSale(merchant, Resource.Bread).Price < sale.Price);

        game.Stock[Resource.Gold] = 100;
        merchant.Stock[Resource.Salt] = 3;
        Deal purchase = game.GetPurchase(merchant, Resource.Salt);
        Assert.Equal(3, purchase.Amount);
        Assert.True(game.TryBuy(Resource.Salt));
        Assert.Equal((3, 0, 100 - purchase.Price), (game.Stock[Resource.Salt], merchant.Stock[Resource.Salt], game.Stock[Resource.Gold]));
        Assert.False(game.TryBuy(Resource.Salt));
        Assert.True(goldInAll > 0);
    }

    [Fact]
    public void NobodySpendsGoldTheyDoNotHave()
    {
        GameState game = WithMerchant(out Merchant merchant);
        merchant.Stock[Resource.Clothes] = 5;
        Assert.False(game.TryBuy(Resource.Clothes));
        Assert.Equal(5, merchant.Stock[Resource.Clothes]);

        // With little gold the merchant takes only part of it.
        merchant.Stock[Resource.Gold] = 3;
        merchant.Stock[Resource.Bread] = 40;
        Deal deal = game.GetSale(merchant, Resource.Bread);
        Assert.InRange(deal.Amount, 1, 9);
        Assert.True(game.TrySell(Resource.Bread));
        merchant.Stock[Resource.Gold] = 0;
        Assert.False(game.TrySell(Resource.Bread));
    }

    [Fact]
    public void PaidSoldiersEatNormally()
    {
        GameState game = NewGameWithFood();
        List<Resident> soldiers = game.Residents.Where(r => !r.IsLeader).Take(2).ToList();
        foreach (Resident soldier in soldiers) soldier.Soldier = SoldierKind.Swordsman;
        game.Stock[Resource.Gold] = 1;

        Barracks.PaySoldiers(game);
        Assert.Equal((1, 0), (soldiers.Count(s => s.IsPaid), game.Stock[Resource.Gold]));
        Assert.Equal(game.Residents.Count + 1, Provisions.CountPortions(game));

        game.Stock[Resource.Gold] = 10;
        game.PaysSoldiers = false;
        Barracks.PaySoldiers(game);
        Assert.Equal((0, 10), (soldiers.Count(s => s.IsPaid), game.Stock[Resource.Gold]));
        Assert.Equal(game.Residents.Count + 2, Provisions.CountPortions(game));
    }

    [Fact]
    public void ClothesKeepWarmAndWearOutInWinter()
    {
        Resident Person(int clothes) => new() { Id = 1, Name = "Test", ClothesTicks = clothes };
        Resident bare = Person(0), dressed = Person(Work.ClothesDuration);
        for (int i = 0; i < 200; i++)
        {
            Needs.Advance(bare, In(Season.Winter), isNearFire: false, hasHome: true);
            Needs.Advance(dressed, In(Season.Winter), isNearFire: false, hasHome: true);
        }
        Assert.Equal(100 - bare.Warmth, 2 * (100 - dressed.Warmth), 1f);
        Assert.Equal(Work.ClothesDuration - 200, dressed.ClothesTicks);
        Needs.Advance(dressed, In(Season.Summer), isNearFire: false, hasHome: true);
        Assert.Equal(Work.ClothesDuration - 200, dressed.ClothesTicks);
    }

    [Fact]
    public void SaltSeasonsManyMealsAndLiftsTheMood()
    {
        GameState game = NewGameWithFood();
        game.Stock[Resource.Salt] = 1;
        Assert.Equal(20, Enumerable.Range(0, 30).Count(_ => Work.TrySaltMeal(game)));

        Resident Person(bool salted) => new() { Id = 1, Name = "Test", Contentment = 100, HasSaltedFood = salted, Satiety = 60 };
        Resident plain = Person(false), happy = Person(true);
        for (int i = 0; i < 1000; i++)
        {
            foreach (Resident r in new[] { plain, happy })
            {
                r.Satiety = 60;
                r.Warmth = 60;
                Needs.Advance(r, In(Season.Spring), isNearFire: false, hasHome: true);
            }
        }
        Assert.InRange(happy.Contentment - plain.Contentment, 8, 12);
    }

    [Fact]
    public void WelcomeGoldIsPaidAtOnceOrWhenThePromiseIsKept()
    {
        GameState game = NewGameWithFood();
        game.Stock[Resource.Gold] = Wishes.WelcomeGold - 1;
        Assert.False(Wishes.IsMet(game, Wish.Gold, 5));
        Resident resident = game.Residents.First(r => !r.IsLeader);
        game.OpenPromises.Add(new Promise(resident.Id, Wish.Gold, game.Date.Tick + 3000));
        Promises.Update(game);
        Assert.Single(game.Promises);

        game.Stock[Resource.Gold] = Wishes.WelcomeGold + 2;
        Promises.Update(game);
        Assert.Empty(game.Promises);
        Assert.Equal(2, game.Stock[Resource.Gold]);
        Assert.Contains(game.TakeNews(), n => n is PromiseEnded { WasKept: true, Wish: Wish.Gold });
    }

    [Fact]
    public void AcceptingTheOfferCostsTheWelcomeGold()
    {
        for (int seed = 1; seed < 40; seed++)
        {
            GameState game = NewGameWithFood(seed);
            game.Reputation = 100;
            game.Stock[Resource.Gold] = 50;
            var stranger = new Stranger { Person = StartingVillage.CreatePerson(game, game.Leader!.Tile), Wish = Wish.Gold };
            game.AddStranger(stranger);
            if (Persuasion.MakeOffer(game, stranger, Offer.Wish) != OfferResult.Accepted) continue;
            Assert.Equal(50 - Wishes.WelcomeGold, game.Stock[Resource.Gold]);
            Assert.Empty(game.Promises);
            return;
        }
        Assert.Fail("Nobody agreed.");
    }

    [Fact]
    public void MineDigsGoldNearAGoldVein()
    {
        GameState game = GameState.NewGame(42);
        game.Stock[Resource.Bread] = 1000;
        for (int i = 0; i < 4; i++)
        {
            TilePos vein = new(game.Map.Start.X - 1 + i, game.Map.Start.Y + 8);
            game.Map.SetTree(vein.X, vein.Y, false);
            game.Map.SetTerrain(vein.X, vein.Y, Terrain.Grass);
            game.Map.SetDeposit(vein, Deposit.Gold);
        }
        Player.BuildFinished(game, StructureKind.Mine);
        // Once there is enough iron, only gold is mined.
        game.Stock[Resource.Iron] = 50;
        for (int i = 0; i < 1500; i++) game.Advance();
        Assert.InRange(game.Stock[Resource.Gold], 8, 100);
        Assert.Equal(50, game.Stock[Resource.Iron]);
    }

    [Fact]
    public void MerchantSurvivesSaving()
    {
        GameState game = WithMerchant(out _);
        game.PaysSoldiers = false;
        game.Stock[Resource.Salt] = 2;
        for (int i = 0; i < 200; i++) game.Advance();
        GameState loaded = SaveSerializer.Deserialize(SaveSerializer.Serialize(game));
        for (int i = 0; i < 1500; i++)
        {
            game.Advance();
            loaded.Advance();
        }
        Assert.Equal(SaveSerializer.Serialize(game), SaveSerializer.Serialize(loaded));
    }

    [Fact]
    public void OlderSavesGetGoldAndMerchants()
    {
        GameState game = NewGameWithFood();
        BanditBehavior.PitchCamp(game);
        JsonNode save = JsonNode.Parse(SaveSerializer.Serialize(game))!;
        save["Version"] = 12;
        JsonObject village = save["Village"]!.AsObject();
        foreach (JsonArray list in new[] { village["Stock"]!.AsArray(), village["Camp"]!["Loot"]!.AsArray(), village["Camp"]!["Plundered"]!.AsArray() })
        {
            while (list.Count > 10) list.RemoveAt(list.Count - 1);
        }
        foreach (string name in new[] { "Merchant", "NextMerchantTick", "SaltedMeals", "PaysSoldiers" }) village.Remove(name);

        GameState loaded = SaveSerializer.Deserialize(save.ToJsonString());
        Assert.True(loaded.PaysSoldiers);
        Assert.Equal((500, 0), (loaded.Stock[Resource.Bread], loaded.Stock[Resource.Gold]));
        for (int i = 0; i <= GameDate.TicksPerDay; i++) loaded.Advance();
        Assert.NotNull(loaded.Merchant);
    }

    private static GameState NewGameWithFood(int seed = 42)
    {
        GameState game = GameState.NewGame(seed);
        game.Stock[Resource.Bread] = 500;
        return game;
    }

    private static GameState WithMerchant(out Merchant merchant)
    {
        GameState game = NewGameWithFood();
        for (int i = 0; i < 20 && game.Merchant is null; i++) MerchantBehavior.TryArrive(game);
        for (int i = 0; i < 600 && game.Merchant is { IsTrading: false }; i++) game.Advance();
        merchant = game.Merchant!;
        Assert.True(merchant.IsTrading);
        return game;
    }

    private static Surroundings In(Season season) => new(new GameDate((long)season * GameDate.TicksPerSeason));
}
