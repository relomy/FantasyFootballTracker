namespace FantasyFootball.Infrastructure.Tests;

// GetRostersAsync: standings that are not whole numbers are unreported, not a failed load.
public partial class SleeperProviderTests
{
    [Fact]
    public async Task GetRostersAsync_Treats_Non_Integer_Standings_As_Unreported_Not_A_Failed_Load()
    {
        var (sut, _, http) = BuildProviderWithStub(
            new Dictionary<string, string>
            {
                ["v1/league/demo-league/users"] =
                    """[ { "user_id":"u1", "display_name":"Alice" } ]""",
                ["v1/league/demo-league/rosters"] = """
                [
                  { "roster_id":1, "owner_id":"u1", "players": ["p1"],
                    "settings": { "wins":7.5, "losses":"3", "ties":"x", "fpts":1141.5, "fpts_decimal":{} } }
                ]
                """,
            }
        );
        using var ownedHttp = http;

        var roster = await sut.GetRostersAsync("demo-league");

        var team = Assert.Single(roster.Teams).Team;
        Assert.Equal((null, 3, null, null), (team.Wins, team.Losses, team.Ties, team.PointsFor));
    }
}
