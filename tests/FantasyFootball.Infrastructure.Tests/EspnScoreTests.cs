using FantasyFootball.Infrastructure.Providers.Espn;

namespace FantasyFootball.Infrastructure.Tests;

// The one reading of an ESPN schedule entry's result: winner, over, and each side's score.
public sealed class EspnScoreTests
{
    [Theory]
    [InlineData("HOME", "Home", true)]
    [InlineData("AWAY", "Away", true)]
    [InlineData("TIE", "None", true)]
    [InlineData("UNDECIDED", "None", false)]
    [InlineData(null, "None", false)]
    public void Read_Takes_The_Winner_And_Over_From_Espns_Word(
        string? word,
        string winner,
        bool over
    )
    {
        var result = EspnScore.Read(word, new(80, null), new(90, null));

        Assert.Equal((winner, over), (result.Winner.ToString(), result.Over));
    }

    [Theory]
    [InlineData("HOME", 0, 0)]
    [InlineData("AWAY", 0, 0)]
    [InlineData("TIE", 0, 0)]
    [InlineData("UNDECIDED", null, null)]
    [InlineData(null, null, null)]
    public void Read_Shows_A_Zero_Total_Only_Once_Over(string? word, int? home, int? away)
    {
        var result = EspnScore.Read(word, new(0, null), new(0, null));

        Assert.Equal((home, away), (result.HomeScore, result.AwayScore));
    }

    [Theory]
    [InlineData("HOME")]
    [InlineData("AWAY")]
    [InlineData("TIE")]
    [InlineData("UNDECIDED")]
    [InlineData(null)]
    public void Read_Prefers_The_Live_Score_And_Shows_A_Non_Zero_Total(string? word)
    {
        var live = EspnScore.Read(word, new(0, 12.5m), new(0, 7m));
        var total = EspnScore.Read(word, new(80, null), new(70.5m, null));

        Assert.Equal((12.5m, 7m), (live.HomeScore, live.AwayScore));
        Assert.Equal((80m, 70.5m), (total.HomeScore, total.AwayScore));
    }

    [Theory]
    [InlineData("UNDECIDED")]
    [InlineData(null)]
    [InlineData("TIE")]
    public void Read_Treats_A_Past_Week_As_Over_And_Never_Infers_A_Winner(string? word)
    {
        var result = EspnScore.Read(word, new(0, null), new(0, null), pastWeek: true);

        Assert.True(result.Over);
        Assert.Equal(EspnWinner.None, result.Winner);
        Assert.Equal((0m, 0m), (result.HomeScore, result.AwayScore));
    }

    [Fact]
    public void Read_Names_No_Winner_From_The_Higher_Score()
    {
        var result = EspnScore.Read("UNDECIDED", new(0, 50), new(0, 10));

        Assert.Equal(EspnWinner.None, result.Winner);
    }
}
