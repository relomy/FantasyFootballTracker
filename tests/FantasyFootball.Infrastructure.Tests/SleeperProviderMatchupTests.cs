using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Errors;
using Xunit;

namespace FantasyFootball.Infrastructure.Tests;

// GetMatchupAsync: the viewer's pairing, read from Fixtures/sleeper-matchups.json (a real
// GET /v1/league/{id}/matchups/15 capture from a 12-roster league in a bracket week: rosters 3/5,
// 2/4, 7/10 and 11/12 are paired, rosters 1, 6, 8 and 9 have a null matchup_id) and the NFL state's
// week. Player ids are Sleeper's own numeric strings; team and owner names are made up here.
public partial class SleeperProviderTests
{
    private const string MatchupsFixture = "sleeper-matchups.json";

    // The state's week, not its Wednesday-rolled leg, names the matchup week (leg 16, week 15).
    private const string RegularWeek15 =
        """{ "season_type":"regular", "season":"2026", "week": 15, "leg": 16 }""";

    private static string Matchups() =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", MatchupsFixture));

    private static IEnumerable<int> Teams() => Enumerable.Range(1, 12);

    private static string Json(IEnumerable<string> items) => $"[{string.Join(",", items)}]";

    private static string[] Starters(int rosterId) =>
        System
            .Text.Json.JsonDocument.Parse(Matchups())
            .RootElement.EnumerateArray()
            .Single(e => e.GetProperty("roster_id").GetInt32() == rosterId)
            .GetProperty("starters")
            .EnumerateArray()
            .Select(x => x.GetString()!)
            .ToArray();

    private static Dictionary<string, string> MatchupRoutes(string state = RegularWeek15) =>
        new()
        {
            ["v1/state/nfl"] = state,
            ["v1/league/demo-league/matchups/15"] = Matchups(),
            ["v1/league/demo-league/users"] = Json(
                Teams()
                    .Select(n =>
                        $$"""{ "user_id":"u{{n}}", "display_name":"Owner {{n}}", "metadata": { "team_name":"Team {{n}}" } }"""
                    )
            ),
            ["v1/league/demo-league/rosters"] = Json(
                Teams()
                    .Select(n => $$"""{ "roster_id":{{n}}, "owner_id":"u{{n}}", "players":[] }""")
            ),
        };

    [Fact]
    public async Task GetMatchupAsync_Returns_The_Paired_Roster_And_Its_Starters_For_The_State_Week()
    {
        var (sut, stub, http) = BuildProviderWithStub(MatchupRoutes());
        using var ownedHttp = http;

        var matchup = await sut.GetMatchupAsync("demo-league", "r3");

        Assert.Equal(15, matchup.Week);
        Assert.Equal(new TeamDto("r5", "Team 5", "Owner 5"), matchup.Opponent);
        Assert.Equal(Starters(5), matchup.Starters.Select(p => p.PlayerId));
        Assert.All(matchup.Starters, p => Assert.Equal(RosterSlot.Starter, p.Slot));
        Assert.Contains("v1/league/demo-league/matchups/15", stub.RequestedPaths);
    }

    [Fact]
    public async Task GetMatchupAsync_Pairs_Either_Side_Of_The_Matchup()
    {
        var (sut, _, http) = BuildProviderWithStub(MatchupRoutes());
        using var ownedHttp = http;

        var matchup = await sut.GetMatchupAsync("demo-league", "r5");

        Assert.Equal("r3", matchup.Opponent?.TeamId);
        Assert.Equal("Team 3", matchup.Opponent?.Name);
        Assert.Equal(Starters(3), matchup.Starters.Select(p => p.PlayerId));
    }

    [Theory]
    [InlineData("r1")] // matchup_id is null: not in this week's bracket
    [InlineData("r9")] // matchup_id is null as well
    [InlineData("r99")] // not in the payload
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

        var matchup = await sut.GetMatchupAsync("demo-league", "r3");

        Assert.Equal(MatchupDto.None(), matchup);
        Assert.DoesNotContain(stub.RequestedPaths, p => p.Contains("matchups"));
    }

    [Fact]
    public async Task GetMatchupAsync_Throws_ProviderUnavailable_When_The_Matchups_Are_Not_Found()
    {
        var routes = MatchupRoutes();
        routes.Remove("v1/league/demo-league/matchups/15");
        var (sut, stub, http) = BuildProviderWithStub(routes);
        using var ownedHttp = http;
        stub.AddJson("v1/league/demo-league/matchups/15", "{}", System.Net.HttpStatusCode.NotFound);

        var ex = await Assert.ThrowsAsync<ProviderUnavailableException>(() =>
            sut.GetMatchupAsync("demo-league", "r3")
        );
        Assert.Contains("demo-league", ex.Message);
    }

    [Fact]
    public async Task GetMatchupAsync_Throws_ProviderUnavailable_When_The_Rosters_Are_Not_Found()
    {
        var routes = MatchupRoutes();
        routes.Remove("v1/league/demo-league/rosters");
        var (sut, stub, http) = BuildProviderWithStub(routes);
        using var ownedHttp = http;
        stub.AddJson("v1/league/demo-league/rosters", "{}", System.Net.HttpStatusCode.NotFound);

        var ex = await Assert.ThrowsAsync<ProviderUnavailableException>(() =>
            sut.GetMatchupAsync("demo-league", "r3")
        );
        Assert.Contains("demo-league", ex.Message);
    }

    [Fact]
    public async Task GetMatchupAsync_Drops_The_Empty_Slot_Sentinel_From_The_Starters()
    {
        // The capture has no empty slot, but Sleeper sends "0" for one (a hand-written entry).
        var routes = MatchupRoutes();
        routes["v1/league/demo-league/matchups/15"] = """
            [
              { "roster_id":1, "matchup_id":1, "starters":["4046","0"], "players":["4046"] },
              { "roster_id":2, "matchup_id":1, "starters":["0","6804","0"], "players":["6804"] }
            ]
            """;
        var (sut, _, http) = BuildProviderWithStub(routes);
        using var ownedHttp = http;

        var matchup = await sut.GetMatchupAsync("demo-league", "r1");

        Assert.Equal(["6804"], matchup.Starters.Select(p => p.PlayerId));
    }
}
