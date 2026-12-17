using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Errors;
using Xunit;

namespace FantasyFootball.Infrastructure.Tests;

// GetMatchupAsync: the viewer's pairing, read from Fixtures/sleeper-matchups.json (the shape of
// GET /v1/league/{id}/matchups/{week}) and the NFL state's week.
public partial class SleeperProviderTests
{
    private const string MatchupsFixture = "sleeper-matchups.json";

    // The state's week, not its Wednesday-rolled leg, names the matchup week (leg 15, week 14).
    private const string RegularWeek14 =
        """{ "season_type":"regular", "season":"2026", "week": 14, "leg": 15 }""";

    private static string Matchups() =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", MatchupsFixture));

    private static Dictionary<string, string> MatchupRoutes(string state = RegularWeek14) =>
        new()
        {
            ["v1/state/nfl"] = state,
            ["v1/league/demo-league/matchups/14"] = Matchups(),
            ["v1/league/demo-league/users"] = """
                [
                  { "user_id":"u1", "display_name":"Alice", "metadata": { "team_name":"Alpha" } },
                  { "user_id":"u2", "display_name":"Bob",   "metadata": { "team_name":"Bravo" } },
                  { "user_id":"u3", "display_name":"Cara" }
                ]
                """,
            ["v1/league/demo-league/rosters"] = """
                [
                  { "roster_id":1, "owner_id":"u1", "players":["p-101"] },
                  { "roster_id":2, "owner_id":"u2", "players":["p-201"] },
                  { "roster_id":3, "owner_id":"u3", "players":[] }
                ]
                """,
        };

    [Fact]
    public async Task GetMatchupAsync_Returns_The_Paired_Roster_And_Its_Starters_For_The_State_Week()
    {
        var (sut, stub, http) = BuildProviderWithStub(MatchupRoutes());
        using var ownedHttp = http;

        var matchup = await sut.GetMatchupAsync("demo-league", "r1");

        Assert.Equal(14, matchup.Week);
        Assert.Equal(new TeamDto("r2", "Bravo", "Bob"), matchup.Opponent);
        Assert.Equal(["p-201", "w-303"], matchup.Starters.Select(p => p.PlayerId));
        Assert.All(matchup.Starters, p => Assert.Equal(RosterSlot.Starter, p.Slot));
        Assert.Equal("Bijan Robinson", matchup.Starters[0].FullName);
        Assert.Contains("v1/league/demo-league/matchups/14", stub.RequestedPaths);
    }

    [Fact]
    public async Task GetMatchupAsync_Pairs_Either_Side_Of_The_Matchup()
    {
        var (sut, _, http) = BuildProviderWithStub(MatchupRoutes());
        using var ownedHttp = http;

        var matchup = await sut.GetMatchupAsync("demo-league", "r2");

        Assert.Equal("r1", matchup.Opponent?.TeamId);
        Assert.Equal("Alpha", matchup.Opponent?.Name);
        // The "0" empty-slot sentinel is not a starter.
        Assert.Equal(["p-101", "p-102"], matchup.Starters.Select(p => p.PlayerId));
    }

    [Theory]
    [InlineData("r3")] // matchup_id is null: no pairing yet
    [InlineData("r9")] // not in the payload
    [InlineData("t1")] // not a Sleeper team id
    [InlineData("")]
    public async Task GetMatchupAsync_Has_No_Opponent_When_There_Is_No_Pairing(string teamId)
    {
        var (sut, _, http) = BuildProviderWithStub(MatchupRoutes());
        using var ownedHttp = http;

        var matchup = await sut.GetMatchupAsync("demo-league", teamId);

        Assert.Null(matchup.Opponent);
        Assert.Empty(matchup.Starters);
    }

    [Fact]
    public async Task GetMatchupAsync_Has_No_Week_Or_Opponent_Outside_The_Regular_Season()
    {
        var (sut, stub, http) = BuildProviderWithStub(
            MatchupRoutes("""{ "season_type":"off", "season":"2026", "week": 1 }""")
        );
        using var ownedHttp = http;

        var matchup = await sut.GetMatchupAsync("demo-league", "r1");

        Assert.Equal(MatchupDto.None(), matchup);
        Assert.DoesNotContain(stub.RequestedPaths, p => p.Contains("matchups"));
    }

    [Fact]
    public async Task GetMatchupAsync_Throws_ProviderUnavailable_When_The_Matchups_Are_Not_Found()
    {
        var routes = MatchupRoutes();
        routes.Remove("v1/league/demo-league/matchups/14");
        var (sut, stub, http) = BuildProviderWithStub(routes);
        using var ownedHttp = http;
        stub.AddJson("v1/league/demo-league/matchups/14", "{}", System.Net.HttpStatusCode.NotFound);

        var ex = await Assert.ThrowsAsync<ProviderUnavailableException>(() =>
            sut.GetMatchupAsync("demo-league", "r1")
        );
        Assert.Contains("demo-league", ex.Message);
    }
}
