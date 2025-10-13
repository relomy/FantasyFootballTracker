using FantasyFootball.Infrastructure.Players;
using Xunit;

public sealed class PlayerSearchScorerTests
{
    [Theory]
    [InlineData("sam la", "Sam LaPorta", "TE", "DET", true)]
    [InlineData("lap", "Sam LaPorta", "TE", "DET", true)]
    [InlineData("kelce", "Travis Kelce", "TE", "KC", true)]
    public void High_scores_for_obvious_matches(
        string q,
        string name,
        string pos,
        string team,
        bool active
    )
    {
        var s = PlayerSearchScorer.Score(q, name, pos, team, active);
        Assert.True(s >= 80);
    }

    [Fact]
    public void Typo_matches_via_fuzzy()
    {
        var s = PlayerSearchScorer.Score("mahoms", "Patrick Mahomes", "QB", "KC", true);
        Assert.True(s >= 60);
    }

    [Fact]
    public void Idp_penalized_vs_offense()
    {
        var idp = PlayerSearchScorer.Score("smith", "Roquan Smith", "LB", "BAL", true);
        var wr = PlayerSearchScorer.Score("smith", "DeVonta Smith", "WR", "PHI", true);
        Assert.True(wr > idp);
    }
}
