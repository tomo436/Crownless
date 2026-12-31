using Crownless.Simulation.Time;
using Xunit;

namespace Crownless.Simulation.Tests;

public class TimeTests
{
    [Theory]
    [InlineData(0, 1, Season.Spring, 1)]
    [InlineData(GameDate.TicksPerDay - 1, 1, Season.Spring, 1)]
    [InlineData(GameDate.TicksPerDay, 1, Season.Spring, 2)]
    [InlineData(GameDate.TicksPerSeason - 1, 1, Season.Spring, 10)]
    [InlineData(GameDate.TicksPerSeason, 1, Season.Summer, 1)]
    [InlineData(GameDate.TicksPerSeason * 2, 1, Season.Autumn, 1)]
    [InlineData(GameDate.TicksPerYear - 1, 1, Season.Winter, 10)]
    [InlineData(GameDate.TicksPerYear, 2, Season.Spring, 1)]
    public void DateFollowsFromTick(long tick, long year, Season season, int day)
    {
        var date = new GameDate(tick);
        Assert.Equal((year, season, day), (date.Year, date.Season, date.DayOfSeason));
        Assert.InRange(date.SeasonProgress, 0f, 0.99999f);
    }

    [Fact]
    public void NegativeTimeIsRejected() => Assert.Throws<ArgumentOutOfRangeException>(() => new GameDate(-1));

    [Fact]
    public void YearTakesTwentyMinutesAtNormalSpeed() =>
        Assert.Equal(20 * 60 * GameDate.TicksPerSecond, GameDate.TicksPerYear);

    [Theory]
    [InlineData(GameSpeed.Paused, 0)]
    [InlineData(GameSpeed.Normal, 600)]
    [InlineData(GameSpeed.Fast, 1200)]
    [InlineData(GameSpeed.VeryFast, 3000)]
    public void SpeedIsIndependentOfFrameRate(GameSpeed speed, int expectedPerMinute)
    {
        foreach (int framesPerSecond in new[] { 24, 60, 144, 1000 })
        {
            var clock = new TickClock { Speed = speed };
            int ticks = 0;
            for (int i = 0; i < 60 * framesPerSecond; i++) ticks += clock.Advance(1.0 / framesPerSecond);
            Assert.InRange(ticks, Math.Max(0, expectedPerMinute - 1), expectedPerMinute);
        }
    }

    [Fact]
    public void LongFreezeIsNotCaughtUp()
    {
        var clock = new TickClock { Speed = GameSpeed.VeryFast };
        Assert.InRange(clock.Advance(60), 1, 13);
        Assert.InRange(clock.Advance(0), 0, 0);
    }
}
