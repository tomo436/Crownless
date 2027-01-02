using Crownless.Simulation.Saving;
using Xunit;

namespace Crownless.Simulation.Tests;

public class SaveSummaryTests
{
    [Fact]
    public void DescribesASaveGameWithoutLoadingIt()
    {
        GameState game = GameState.NewGame(42);
        for (int i = 0; i < 500; i++) game.Advance();
        SaveSummary summary = Assert.IsType<SaveSummary>(SaveSummary.Read(SaveSerializer.Serialize(game)));
        Assert.Equal((500L, game.Residents.Count, game.Leader!.Name, 42), (summary.Date.Tick, summary.Residents, summary.Leader, summary.Seed));
    }

    [Theory]
    [InlineData("")]
    [InlineData("no save game")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("""{"Village":{"Residents":3}}""")]
    [InlineData("""{"Tick":-1,"Map":{"Seed":1},"Village":{"Residents":[]}}""")]
    [InlineData("""{"Tick":1,"Map":{"Seed":"a"},"Village":{"Residents":[]}}""")]
    public void AnythingElseIsNotReadable(string text) => Assert.Null(SaveSummary.Read(text));
}
