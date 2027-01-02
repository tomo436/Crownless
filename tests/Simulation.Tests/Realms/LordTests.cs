using System.Text.Json.Nodes;
using Crownless.Simulation.Combat;
using Crownless.Simulation.Economy;
using Crownless.Simulation.Neighbors;
using Crownless.Simulation.People;
using Crownless.Simulation.Realms;
using Crownless.Simulation.Saving;
using Crownless.Simulation.Time;
using Xunit;
using static Crownless.Simulation.Tests.KingdomTests;

namespace Crownless.Simulation.Tests;

/// <summary>Your village as a vassal: submission, tribute, protection, ransom and revolt.</summary>
public class LordTests
{
    private static (GameState Game, Kingdom Kingdom, Neighbor Capital, Neighbor Vassal) StartAsVassal(TributeLevel tribute = TributeLevel.Medium, int residents = 12)
    {
        (GameState game, Kingdom kingdom, Neighbor capital, Neighbor vassal) = Start(residents);
        LordBehavior.Bind(game, kingdom, tribute);
        game.TakeNews();
        return (game, kingdom, capital, vassal);
    }

    private static GameState At(GameState game, long tick)
    {
        JsonNode save = JsonNode.Parse(SaveSerializer.Serialize(game))!;
        save["Tick"] = tick;
        return SaveSerializer.Deserialize(save.ToJsonString());
    }

    [Fact]
    public void DefeatMakesYouAVassal()
    {
        (GameState game, Neighbor capital) = StartSiege();
        List<News> news = RunUntil(game, () => game.Lord is not null, 4);
        Assert.Contains(new BecameVassal(capital.Name, TributeLevel.Medium), news);
        Assert.Contains(news, n => n is VillageSacked);
        Assert.Equal(capital.Id, game.Lord!.KingdomId);
        Assert.False(game.IsLost);
        // Nothing works while the army is not home.
        game.Stock[Resource.Gold] = 1000;
        Assert.Equal(FreedomProblem.ArmyNear, game.CheckRevolt());
        Assert.False(game.TryRevolt());
        Assert.False(game.TryBuyFreedom());
    }

    [Fact]
    public void YouCanSubmitToTheEnvoy()
    {
        (GameState game, Kingdom kingdom, Neighbor capital, _) = Start();
        ReceiveEnvoy(game, kingdom);
        int goods = game.Stock.Contents.Sum(g => g.Amount);
        float reputation = game.Reputation;
        Assert.True(game.CanAnswer(EnvoyAnswer.Submit));
        Assert.True(game.TryAnswer(EnvoyAnswer.Submit));
        Assert.Equal(TributeLevel.Low, game.Lord!.Tribute);
        Assert.Equal(goods, game.Stock.Contents.Sum(g => g.Amount));
        Assert.True(game.Reputation < reputation);
        Assert.Contains(new BecameVassal(capital.Name, TributeLevel.Low), game.TakeNews());
        Assert.Null(game.Invasion);
        RunUntil(game, () => game.Envoy is null, 4);
    }

    [Fact]
    public void YourOwnVassalsStayButLoseTrust()
    {
        (GameState game, Kingdom kingdom, _, _) = Start();
        Neighbor mine = game.Neighbors.First(n => game.KingdomOf(n) is null);
        RealmBehavior.Subjugate(game, mine);
        Assert.True(MarchBehavior.TryStart(game, kingdom, mine, isWar: false));
        float loyalty = mine.Vassalage!.Loyalty;
        LordBehavior.Bind(game, kingdom, TributeLevel.Medium);
        Assert.Equal(loyalty - 10, mine.Vassalage!.Loyalty);
        Assert.Null(kingdom.March);
    }

    [Theory]
    [InlineData(TributeLevel.Low, 0.08, 0.1)]
    [InlineData(TributeLevel.Medium, 0.16, 0.2)]
    [InlineData(TributeLevel.High, 0.3, 0.4)]
    public void TributeIsPaidThreeTimesAYear(TributeLevel level, double goods, double gold)
    {
        (GameState game, _, Neighbor capital, _) = StartAsVassal(level);
        for (int season = 1; season <= 4; season++)
        {
            GameState later = At(game, season * GameDate.TicksPerSeason);
            int bread = later.Stock[Resource.Bread], coins = later.Stock[Resource.Gold], theirs = later.FindNeighbor(capital.Id)!.Stock[Resource.Gold];
            LordBehavior.StartDay(later);
            bool isWinter = season == 3;
            Assert.Equal(isWinter ? 0 : (int)(bread * goods), bread - later.Stock[Resource.Bread]);
            Assert.Equal(isWinter ? 0 : (int)(coins * gold), coins - later.Stock[Resource.Gold]);
            Assert.Equal(coins - later.Stock[Resource.Gold], later.FindNeighbor(capital.Id)!.Stock[Resource.Gold] - theirs);
        }
        // Nothing is due in the middle of the season.
        GameState between = At(game, GameDate.TicksPerSeason + GameDate.TicksPerDay);
        LordBehavior.StartDay(between);
        Assert.Empty(between.TakeNews());
    }

    [Fact]
    public void TheLordLeavesFoodForAFewDays()
    {
        (GameState game, _, _, _) = StartAsVassal(TributeLevel.High);
        game.Stock[Resource.Meat] = 0;
        game.Stock[Resource.Bread] = 10;
        Assert.True(Provisions.DaysOfFood(game) < 5);
        Assert.DoesNotContain(game.GetOwnTribute(), g => g.Resource == Resource.Bread);
    }

    [Fact]
    public void TributeEasesAfterAQuietYear()
    {
        (GameState game, _, Neighbor capital, _) = StartAsVassal(TributeLevel.High);
        game = At(game, GameDate.TicksPerYear);
        LordBehavior.StartDay(game);
        Assert.Equal(TributeLevel.Medium, game.Lord!.Tribute);
        Assert.Contains(new TributeEased(capital.Name, TributeLevel.Medium), game.TakeNews());
        LordBehavior.StartDay(game);
        Assert.Equal(TributeLevel.Medium, game.Lord.Tribute);
        game = At(game, 2 * GameDate.TicksPerYear);
        LordBehavior.StartDay(game);
        game = At(game, 3 * GameDate.TicksPerYear);
        LordBehavior.StartDay(game);
        Assert.Equal(TributeLevel.Low, game.Lord!.Tribute);
    }

    [Fact]
    public void NobodyThreatensAVassal()
    {
        (GameState game, _, _, _) = StartAsVassal();
        game.TruceTick = 0;
        for (int i = 0; i < 500; i++)
        {
            KingdomBehavior.StartDay(game);
            foreach (Kingdom kingdom in game.Kingdoms) Assert.True(kingdom.March is null or { IsWar: true });
        }
        Assert.Null(game.Envoy);
        Assert.Null(game.Invasion);
    }

    [Fact]
    public void TheLordSendsGuardsAgainstBandits()
    {
        (GameState game, _, Neighbor capital, _) = StartAsVassal();
        BanditBehavior.PitchCamp(game);
        BanditCamp camp = game.Camp!;
        camp.NextRaidTick = game.Date.Tick + 2 * GameDate.TicksPerDay + 1;
        int villagers = game.Villagers, theirs = capital.Residents;
        List<News> news = RunUntil(game, () => game.Residents.Any(r => r.IsLevy), 1);
        GuardsArrived arrived = Assert.Single(news.OfType<GuardsArrived>());
        Assert.Equal(capital.Name, arrived.Kingdom);
        Assert.InRange(arrived.Count, 2, 8);
        Assert.Equal(villagers, game.Villagers);
        Assert.Equal(theirs - arrived.Count, capital.Residents);
        Squad squad = game.Squads.First(s => s.IsLevy);
        Assert.True(game.IsGuest(squad));
        // They are only here for protection and do not march to foreign villages.
        Assert.Equal(CampaignProblem.SquadBusy, CampaignBehavior.Check(game, capital, [squad.Id]));

        // Anyone who pays no longer needs them.
        Assert.True(game.TryPayBandits());
        RunUntil(game, () => !game.Residents.Any(r => r.IsLevy), 1);
        Assert.InRange(capital.Residents, theirs - 1, theirs + 1);
    }

    [Fact]
    public void GuardsStayDuringTheRaidAndLeaveAfterwards()
    {
        (GameState game, _, _, _) = StartAsVassal();
        BanditBehavior.PitchCamp(game);
        game.Camp!.NextRaidTick = game.Date.Tick + 2 * GameDate.TicksPerDay + 1;
        RunUntil(game, () => game.Camp is { IsRaiding: true }, 4);
        for (int i = 0; i < 30; i++) game.Advance();
        Assert.Contains(game.Residents, r => r.IsLevy);
        RunUntil(game, () => game.Camp is not { IsRaiding: true }, 4);
        RunUntil(game, () => !game.Residents.Any(r => r is { IsLevy: true }), 1);
    }

    [Fact]
    public void FewerBanditsDareToCome()
    {
        (GameState game, Kingdom kingdom, _, _) = Start(40);
        int alone = BanditBehavior.GetRaidSize(game);
        LordBehavior.Bind(game, kingdom, TributeLevel.Low);
        Assert.Equal((int)Math.Ceiling(alone * 0.6), BanditBehavior.GetRaidSize(game));
    }

    [Fact]
    public void FreePeopleGetNoGuards()
    {
        (GameState game, _, _, _) = Start(12);
        BanditBehavior.PitchCamp(game);
        LordBehavior.SendGuards(game);
        Assert.DoesNotContain(game.Residents, r => r.IsLevy);
    }

    [Fact]
    public void FreedomCanBeBought()
    {
        (GameState game, Kingdom kingdom, Neighbor capital, _) = StartAsVassal();
        int price = game.FreedomPrice;
        Assert.Equal(40 + 3 * 12, price);
        game.Stock[Resource.Gold] = price - 1;
        Assert.Equal(FreedomProblem.NotEnoughGold, game.CheckFreedomRansom());
        Assert.False(game.TryBuyFreedom());

        game.Stock[Resource.Gold] = price + 5;
        int theirs = capital.Stock[Resource.Gold];
        Assert.True(game.TryBuyFreedom());
        Assert.Null(game.Lord);
        Assert.Equal(5, game.Stock[Resource.Gold]);
        Assert.Equal(theirs + price, capital.Stock[Resource.Gold]);
        Assert.Equal(game.Date.Tick + GameDate.TicksPerYear, kingdom.PeaceUntilTick);
        Assert.Null(game.Invasion);
        Assert.Contains(new BecameFree(capital.Name, FreedomReason.Ransom), game.TakeNews());
        Assert.Equal(FreedomProblem.NoLord, game.CheckRevolt());
    }

    [Fact]
    public void ARevoltBringsAnArmy()
    {
        (GameState game, _, Neighbor capital, _) = StartAsVassal();
        int size = game.GetPunishmentSize();
        Assert.True(size >= InvasionBehavior.MinSize);
        Assert.True(game.TryRevolt());
        Assert.Null(game.Lord);
        Assert.Equal(size, game.Invasion!.Size);
        Assert.True(game.Invasion.IsPunishment);
        Assert.Equal([new RoseAgainstLord(capital.Name), new InvasionAnnounced(capital.Name, size, 3 + game.GetTravelDays(capital))], game.TakeNews());
    }

    [Fact]
    public void ALostRevoltCostsMoreTribute()
    {
        (GameState game, _, _, _) = StartAsVassal(TributeLevel.Low, residents: 6);
        Assert.True(game.TryRevolt());
        RunUntil(game, () => game.Lord is not null, 25);
        Assert.Equal(TributeLevel.High, game.Lord!.Tribute);
    }

    [Fact]
    public void ARevoltInWinterIsAnsweredInSpring()
    {
        (GameState game, _, _, _) = StartAsVassal();
        foreach (int day in new[] { 28, 30, 35 })
        {
            GameState late = At(game, day * GameDate.TicksPerDay);
            Assert.True(late.TryRevolt());
            Assert.Equal(GameDate.TicksPerYear, late.Invasion!.StartsTick);
        }
    }

    [Fact]
    public void AWeakLordLetsYouGo()
    {
        (GameState game, _, Neighbor capital, Neighbor vassal) = StartAsVassal();
        capital.WoundedFighters = vassal.WoundedFighters = 100;
        Assert.Equal(0, game.GetPunishmentSize());
        GameState revolt = SaveSerializer.Deserialize(SaveSerializer.Serialize(game));
        Assert.True(revolt.TryRevolt());
        Assert.Null(revolt.Invasion);
        Assert.Contains(new BecameFree(capital.Name, FreedomReason.LordTooWeak), revolt.TakeNews());

        game = At(game, GameDate.TicksPerSeason);
        LordBehavior.StartDay(game);
        Assert.Null(game.Lord);
        Assert.Equal([new BecameFree(capital.Name, FreedomReason.LordTooWeak)], game.TakeNews());
    }

    [Fact]
    public void TheKingdomLastsAsLongAsYouServeIt()
    {
        (GameState game, Kingdom kingdom, Neighbor capital, Neighbor vassal) = StartAsVassal();
        vassal.Fealty = null;
        KingdomBehavior.StartDay(game);
        Assert.Contains(kingdom, game.Kingdoms);

        // If the lord's capital is abandoned, you are free.
        capital.Residents = 0;
        KingdomBehavior.StartDay(game);
        Assert.Empty(game.Kingdoms);
        Assert.Null(game.Lord);
        Assert.Contains(new BecameFree(capital.Name, FreedomReason.KingdomFell), game.TakeNews());
    }

    [Fact]
    public void ALordWithoutOtherVassalsStillFightsForYou()
    {
        (GameState game, Kingdom kingdom, Neighbor capital, Neighbor vassal) = StartAsVassal(residents: 6);
        vassal.Fealty = null;
        capital.Stock[Resource.Swords] = 6;
        Assert.True(game.TryRevolt());
        KingdomBehavior.StartDay(game);
        Assert.Contains(kingdom, game.Kingdoms);
        Assert.NotNull(game.Invasion);
        List<News> news = RunUntil(game, () => game.Invasion is null or { State: InvasionState.Returning }, 25);
        Assert.Contains(news, n => n is InvasionRepelled or VillageSacked);
    }

    [Fact]
    public void AttackingYourLordIsARevolt()
    {
        (GameState game, Kingdom kingdom, _, Neighbor vassal) = StartAsVassal();
        KingdomBehavior.Provoke(game, vassal);
        Assert.Null(game.Lord);
        Assert.True(kingdom.IsAngry);
        Assert.True(game.Invasion!.IsPunishment);
    }

    [Fact]
    public void YouCannotTalkVillagesAwayFromYourLord()
    {
        (GameState game, Kingdom kingdom, _, Neighbor vassal) = Start();
        vassal.Relation = 100;
        vassal.Fealty!.Bond.Loyalty = 5;
        game.Leader!.Tile = vassal.Square.First();
        Assert.Equal(NegotiationProblem.None, game.CheckNegotiation(vassal));
        LordBehavior.Bind(game, kingdom, TributeLevel.Low);
        Assert.Equal(NegotiationProblem.HasLord, game.CheckNegotiation(vassal));
    }

    [Fact]
    public void TheLordIsSaved()
    {
        (GameState game, _, _, _) = StartAsVassal(TributeLevel.High);
        BanditBehavior.PitchCamp(game);
        game.Camp!.NextRaidTick = game.Date.Tick + 2 * GameDate.TicksPerDay + 1;
        RunUntil(game, () => game.Residents.Any(r => r.IsLevy), 1);
        string save = SaveSerializer.Serialize(game);
        GameState copy = SaveSerializer.Deserialize(save);
        Assert.Equal(save, SaveSerializer.Serialize(copy));
        for (int i = 0; i < 800; i++)
        {
            game.Advance();
            copy.Advance();
        }
        Assert.Equal(SaveSerializer.Serialize(game), SaveSerializer.Serialize(copy));

        JsonNode broken = JsonNode.Parse(save)!;
        broken["Village"]!["Lord"]!["KingdomId"] = 999;
        Assert.Throws<SaveFormatException>(() => SaveSerializer.Deserialize(broken.ToJsonString()));

        JsonNode old = JsonNode.Parse(SaveSerializer.Serialize(Start().Game))!;
        old["Version"] = 21;
        old["Village"]!.AsObject().Remove("Lord");
        Assert.Null(SaveSerializer.Deserialize(old.ToJsonString()).Lord);
    }

    [Fact]
    public void APunishmentSurvivesLoading()
    {
        (GameState game, _, _, _) = StartAsVassal();
        game.TryRevolt();
        Assert.True(SaveSerializer.Deserialize(SaveSerializer.Serialize(game)).Invasion!.IsPunishment);
    }
}
