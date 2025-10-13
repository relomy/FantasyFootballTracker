using FantasyFootball.Application.Players;
using FantasyFootball.Infrastructure.Players;
using Xunit;

public sealed class FuzzyPlayerSearchRankerTests
{
    private readonly FuzzyPlayerSearchRanker _ranker;

    public FuzzyPlayerSearchRankerTests()
    {
        _ranker = new FuzzyPlayerSearchRanker();
    }

    [Theory]
    [InlineData("sam la", "Sam LaPorta", "TE", "DET")]
    [InlineData("lap", "Sam LaPorta", "TE", "DET")]
    [InlineData("kelce", "Travis Kelce", "TE", "KC")]
    public void High_scores_for_obvious_matches(string q, string name, string pos, string team)
    {
        var s = _ranker.Score(q, name, pos, team);
        Assert.True(s >= 80);
    }

    [Fact]
    public void Typo_matches_via_fuzzy()
    {
        var s = _ranker.Score("mahoms", "Patrick Mahomes", "QB", "KC");
        Assert.True(s >= 60);
    }

    [Fact]
    public void Idp_penalized_vs_offense()
    {
        var idp = _ranker.Score("smith", "Roquan Smith", "LB", "BAL");
        var wr = _ranker.Score("smith", "DeVonta Smith", "WR", "PHI");
        Assert.True(wr > idp);
    }

    [Fact]
    public void Ranking_PrefixBeatsInfixAndTypo()
    {
        var q = "mcca";
        var candidates = new[]
        {
            ("Christian McCaffrey", "RB", "SF"),
            ("Elijah McCann", "WR", "NYJ"),
            ("Christian McCaffery", "RB", "SF"), // typo of target
        };

        var scores = candidates
            .Select(c => (_ranker.Score(q, c.Item1, c.Item2, c.Item3), c.Item1))
            .OrderByDescending(x => x.Item1)
            .ToArray();

        Assert.Equal("Christian McCaffrey", scores[0].Item2); // prefix on last name wins
    }

    [Fact]
    public void InactivePlayers_GetSmallPenalty()
    {
        var active = _ranker.Score("julio", "Julio Jones", "WR", "PHI");
        var retired = _ranker.Score("julio", "Julio Jones", "WR", "RET");
        Assert.True(active > retired);
    }

    [Theory]
    [InlineData("CMC", "Christian McCaffrey", "RB", "SF")]
    [InlineData("d j moore", "D.J. Moore", "WR", "CHI")]
    public void Normalization_IgnoresPunctuationAndCase(
        string q,
        string name,
        string pos,
        string team
    )
    {
        var s = _ranker.Score(q, name, pos, team);
        Assert.True(s > 0);
    }

    [Theory]
    [InlineData("", "Christian McCaffrey", "RB", "SF")]
    [InlineData("   ", "Christian McCaffrey", "RB", "SF")]
    public void EmptyQuery_ReturnsMinValue(string q, string name, string pos, string team)
    {
        var s = _ranker.Score(q, name, pos, team);
        Assert.Equal(int.MinValue, s);
    }

    [Theory]
    [InlineData("Chris McCaffrey", "Christian McCaffrey", "RB", "SF")] // nickname-ish
    [InlineData("cmc", "Christian McCaffrey", "RB", "SF")] // acronym
    public void AbbreviationOrNickname_YieldsPositiveScore(
        string q,
        string name,
        string pos,
        string team
    )
    {
        var s = _ranker.Score(q, name, pos, team);
        Assert.True(s > 0);
    }

    [Fact]
    public void ExtraWhitespace_DoesNotChangeOrdering()
    {
        var a = _ranker.Score("  kelce ", "Travis Kelce", "TE", "KC");
        var b = _ranker.Score("kelce", "Travis Kelce", "TE", "KC");
        Assert.Equal(a, b);
    }

    [Theory]
    [InlineData("Christian McCaffrey", "McCaffrey")]
    [InlineData("Odell Beckham Jr.", "Beckham")]
    [InlineData("Marvin Harrison Jr", "Harrison")]
    [InlineData("Jason St. Brown", "St. Brown")]
    [InlineData("T.J. Hockenson", "Hockenson")]
    public void ExtractLastName_ParsesCommonCases(string fullName, string expected)
    {
        Assert.Equal(expected, FuzzyPlayerSearchRanker.ExtractLastName(fullName));
    }
}
