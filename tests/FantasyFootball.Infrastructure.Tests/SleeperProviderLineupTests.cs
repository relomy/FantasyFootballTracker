using FantasyFootball.Infrastructure.Tests.Http;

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
