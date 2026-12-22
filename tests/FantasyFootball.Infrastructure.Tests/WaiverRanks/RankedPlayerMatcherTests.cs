using FantasyFootball.Application.Players;
using FantasyFootball.Infrastructure.Players;
using FantasyFootball.Infrastructure.WaiverRanks;
using Microsoft.Extensions.Logging.Abstractions;

namespace FantasyFootball.Infrastructure.Tests.WaiverRanks;

public sealed class RankedPlayerMatcherTests
{
    private static readonly PlayerDetail One = new("p1", "Player One", "WR", "KC");
    private static readonly PlayerDetail Two = new("p2", "Player Two", "WR", "KC");
    private static readonly PlayerDetail Defense = new("HOU", "Houston Texans", "DEF", "HOU");

    private static RankedPlayerMatcher Matcher() =>
        new(
            new LoadedPlayersCatalog(
                new PlayersSnapshot(
                    new Dictionary<string, PlayerDetail>
                    {
                        ["p1"] = One,
                        ["p2"] = Two,
                        ["HOU"] = Defense,
                    }
                ),
                new SleeperPlayersIndex([], NullLogger.Instance),
                new Dictionary<string, string>(),
                new Dictionary<string, string> { ["sr-1"] = "p1" }
            ),
            new FuzzyPlayerSearchRanker()
        );

    private static RankedPlayer Ranked(
        string name,
        string team,
        string position,
        string? sportradarId = null
    ) => new(name, team, position, "1", null, null, sportradarId);

    [Fact]
    public void A_sportradar_id_matches_before_the_name()
    {
        var match = Assert.Single(Matcher().Match([Ranked("Someone Else", "KC", "WR", "sr-1")]));

        Assert.Equal(One, match.Player);
    }

    [Fact]
    public void A_team_defense_matches_by_its_team_code()
    {
        var match = Assert.Single(Matcher().Match([Ranked("Texans", "HOU", "DEF")]));

        Assert.Equal(Defense, match.Player);
    }

    [Fact]
    public void A_name_fallback_never_takes_a_player_an_id_already_claimed()
    {
        var matches = Matcher()
            .Match([Ranked("x", "KC", "WR", "sr-1"), Ranked("Player One", "KC", "WR")]);

        Assert.Equal(One, matches[0].Player);
        Assert.Null(matches[1].Player);
    }

    [Fact]
    public void A_name_team_and_position_match_when_there_is_no_id()
    {
        var match = Assert.Single(Matcher().Match([Ranked("Player Two", "KC", "WR")]));

        Assert.Equal(Two, match.Player);
    }
}
