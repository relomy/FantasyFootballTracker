using FantasyFootball.Infrastructure.Tests.Http;
using FantasyFootball.Infrastructure.Tests.Sleeper;

namespace FantasyFootball.Infrastructure.Tests;

// GetLineupPositionsAsync: the lineup positions No roster slot is judged on.
public partial class SleeperProviderTests
{
    // Flex eligibility per ffverse/ffscrapr's Sleeper starter positions (see the wiki's
    // 2026-12-05 roster slot evidence): FLEX = RB/WR/TE, WRRB_FLEX = RB/WR, REC_FLEX = WR/TE,
    // SUPER_FLEX = QB/RB/WR/TE. IDP and bench slots start none of the decided positions.
    [Theory]
    [InlineData("""["QB","RB","WR","TE","FLEX","BN","BN"]""", "QB,RB,TE,WR")]
    [InlineData("""["QB","WRRB_FLEX","REC_FLEX","K","DEF","BN"]""", "DEF,K,QB,RB,TE,WR")]
    [InlineData("""["SUPER_FLEX","DL","LB","DB","IDP_FLEX","BN"]""", "QB,RB,TE,WR")]
    public async Task GetLineupPositionsAsync_Decodes_The_Positions_Its_Lineup_Can_Start(
        string rosterPositions,
        string expected
    )
    {
        var (lineup, _) = await LineupWithRosterPositionsAsync(
            ", \"roster_positions\":" + rosterPositions
        );

        Assert.NotNull(lineup);
        Assert.Equal(expected, string.Join(",", lineup.Order(StringComparer.Ordinal)));
    }

    [Theory]
    [InlineData(""", "roster_positions":["QB","K","SOME_NEW_SLOT"]""")]
    [InlineData(""", "roster_positions":[]""")]
    [InlineData("")]
    public async Task GetLineupPositionsAsync_Is_Unknown_When_A_Slot_Is_Unrecognised_Or_None_Are_Sent(
        string rosterPositionsField
    )
    {
        var (lineup, _) = await LineupWithRosterPositionsAsync(rosterPositionsField);

        Assert.Null(lineup);
    }

    [Fact]
    public async Task GetLineupPositionsAsync_Reuses_The_League_Payload_GetLeagueAsync_Fetched()
    {
        // The ownership snapshot reads the league name first, so the lineup costs no extra call.
        var (_, stub) = await LineupWithRosterPositionsAsync(
            ", \"roster_positions\":[\"QB\",\"K\"]",
            readLeagueFirst: true
        );

        Assert.Single(stub.RequestedPaths, p => p == "v1/league/demo-league");
    }

    [Fact]
    public async Task GetLineupPositionsAsync_Follows_A_Rollover_Once_It_Resolves()
    {
        // The configured 2025 league answers until its successor shows up and the hour-long
        // rollover memo lapses; then the 2026 league's lineup does, never last season's again.
        var clock = new SleeperFixture.SettableClock();
        var (sut, stub, http) = BuildProviderWithStub(
            new Dictionary<string, string>
            {
                ["v1/state/nfl"] =
                    """{ "season_type":"regular", "week":1, "league_season":"2026" }""",
                ["v1/league/old"] =
                    """{ "league_id":"old", "name":"Old", "season":2025, "sport":"nfl", "roster_positions":["QB","BN"] }""",
                ["v1/league/old/users"] = """[ { "user_id":"u1" } ]""",
                ["v1/user/u1/leagues/nfl/2026"] = "[]",
                ["v1/league/new"] =
                    """{ "league_id":"new", "name":"New", "season":2026, "sport":"nfl", "roster_positions":["QB","K","BN"] }""",
            },
            clock
        );
        using var ownedHttp = http;

        var before = await sut.GetLineupPositionsAsync("old");
        stub.AddJson(
            "v1/user/u1/leagues/nfl/2026",
            """[ { "league_id":"new", "name":"New", "season":2026, "sport":"nfl", "previous_league_id":"old" } ]"""
        );
        clock.Now += TimeSpan.FromMinutes(30);
        await sut.GetLeagueAsync("old"); // reads the league name, as the ownership snapshot does
        clock.Now += TimeSpan.FromMinutes(31);
        var after = await sut.GetLineupPositionsAsync("old");

        Assert.NotNull(before);
        Assert.DoesNotContain("K", before);
        Assert.NotNull(after);
        Assert.Contains("K", after);
    }

    private static async Task<(
        IReadOnlySet<string>? Lineup,
        StubHttpMessageHandler Stub
    )> LineupWithRosterPositionsAsync(string rosterPositionsField, bool readLeagueFirst = false)
    {
        var (sut, stub, http) = BuildProviderWithStub(
            new Dictionary<string, string>
            {
                ["v1/league/demo-league"] =
                    $$"""{ "league_id":"demo-league", "name":"Demo", "season":2025, "sport":"nfl"{{rosterPositionsField}} }""",
            }
        );
        using var ownedHttp = http;
        if (readLeagueFirst)
            await sut.GetLeagueAsync("demo-league");
        return (await sut.GetLineupPositionsAsync("demo-league"), stub);
    }
}
