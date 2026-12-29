using System.Net;
using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Players;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;

namespace FantasyFootball.Api.Tests;

// GET /api/players/{playerId}/next-matchup (#385). The test catalog has p1, an RB on SF. The rules
// are tested in EspnNextMatchupSourceTests; this pins the route and its wire shape.
public sealed class NextMatchupApiTests
{
    private const string Route = "/api/players/p1/next-matchup";

    private static ApiTestFactory Factory(ApiTestFactory.FakeNextMatchups source) =>
        new() { NextMatchups = source };

    private static async Task<string> BodyAsync(ApiTestFactory factory, string url = Route)
    {
        var res = await factory.CreateClient().GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        return await res.Content.ReadAsStringAsync();
    }

    [Fact]
    public async Task The_matchup_of_the_players_team_and_position_is_answered()
    {
        var source = new ApiTestFactory.FakeNextMatchups(
            Checked<NextMatchup?, DefenseRankReason>.Of(
                new NextMatchup(17, 1, false, new OpponentDefense("DAL", 28, 27.4, 22.9))
            )
        );
        await using var factory = Factory(source);

        Assert.Equal(
            """{"nextMatchup":{"state":"known","value":{"week":17,"weeksAway":1,"afterBye":false,"defense":{"opponent":"DAL","rank":28,"pointsAllowed":27.4,"averagePointsAllowed":22.9}}}}""",
            await BodyAsync(factory)
        );
        Assert.Equal(("SF", "RB"), Assert.Single(source.Asked));
    }

    [Fact]
    public async Task A_failed_read_is_unknown()
    {
        await using var factory = Factory(
            new ApiTestFactory.FakeNextMatchups(
                Checked<NextMatchup?, DefenseRankReason>.Unknown(DefenseRankReason.ReadFailed)
            )
        );

        Assert.Equal(
            """{"nextMatchup":{"state":"unknown","reason":"readFailed"}}""",
            await BodyAsync(factory)
        );
    }

    [Fact]
    public async Task With_ESPN_enabled_its_source_answers()
    {
        await using var baseFactory = new ApiTestFactory { EspnEnabled = true };
        baseFactory.SleeperApi.State =
            """{ "season_type":"regular", "week":9, "leg":9, "season":"2026" }""";
        await using var factory = baseFactory.WithWebHostBuilder(b =>
            b.ConfigureAppConfiguration(
                (_, cfg) =>
                    cfg.AddInMemoryCollection(
                        new Dictionary<string, string?> { ["Leagues:espn:0"] = "42" }
                    )
            )
        );

        var body = await factory.CreateClient().GetStringAsync(Route);

        // The stubbed schedule lists no teams, so only the ESPN source can say this.
        Assert.Contains("\"state\":\"unknown\"", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task With_ESPN_disabled_it_is_not_offered()
    {
        await using var factory = new ApiTestFactory { EspnEnabled = false };

        Assert.Equal("""{"nextMatchup":null}""", await BodyAsync(factory));
    }

    [Fact]
    public async Task A_player_the_catalog_lacks_is_not_found()
    {
        await using var factory = new ApiTestFactory();

        var res = await factory.CreateClient().GetAsync("/api/players/nobody/next-matchup");

        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
    }
}
