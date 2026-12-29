using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Players;
using FantasyFootball.Infrastructure.Providers.Espn;

namespace FantasyFootball.Api.Tests;

// Defense ranks (#383, GLOSSARY.md "Defense rank") on the roster and matchup routes. The test
// catalog has p1 on SF, who plays at DAL in week 9.
public sealed class DefenseRankApiTests
{
    private const string Schedule = """
        { "settings": { "proTeams": [
          { "id": 25, "abbrev": "SF",  "byeWeek": 11, "proGamesByScoringPeriod": { "9": [
            { "date": 0, "homeProTeamId": 6, "awayProTeamId": 25, "scoringPeriodId": 9 } ] } },
          { "id": 6, "abbrev": "Dal", "byeWeek": 7, "proGamesByScoringPeriod": {} }
        ] } }
        """;

    private static readonly DefenseRanks Ranks = new(
        new Dictionary<string, IReadOnlyDictionary<string, OpponentDefense>>
        {
            ["SF"] = new Dictionary<string, OpponentDefense>
            {
                ["RB"] = new("DAL", 28, 27.4, 22.9),
            },
        }
    );

    private static async Task<JsonElement> PlayerAsync(
        ApiTestFactory factory,
        string url,
        Func<JsonElement, JsonElement> player
    )
    {
        var res = await factory.CreateClient().GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        return player(await res.Content.ReadFromJsonAsync<JsonElement>()).Clone();
    }

    private static Task<JsonElement> RosterPlayerAsync(
        ApiTestFactory factory,
        string provider = "sleeper"
    ) =>
        PlayerAsync(factory, $"/api/leagues/{provider}/123/roster", roster =>
            roster.GetProperty("teams")[0].GetProperty("players")[0]
        );

    private static Task<JsonElement> StarterAsync(ApiTestFactory factory)
    {
        factory.SleeperProvider.Matchup = MatchupDto.Paired(
            9,
            new TeamDto("r2", "Team 2", "Bob"),
            [new PlayerDto("p1", "Player One", "RB", "SF")]
        );
        return PlayerAsync(factory, "/api/leagues/sleeper/123/matchup?teamId=r1", matchup =>
            matchup.GetProperty("starters")[0]
        );
    }

    private static string Defense(JsonElement player) =>
        player.GetProperty("opponentDefense").GetRawText();

    [Fact]
    public async Task Both_routes_carry_the_opponent_its_rank_and_points_allowed()
    {
        await using var factory = new ApiTestFactory();
        factory.SleeperProvider.DefenseRanks = _ => Task.FromResult(Ranks);
        const string Expected =
            """{"state":"known","value":{"opponent":"DAL","rank":28,"pointsAllowed":27.4,"averagePointsAllowed":22.9}}""";

        Assert.Equal(Expected, Defense(await RosterPlayerAsync(factory)));
        Assert.Equal(Expected, Defense(await StarterAsync(factory)));
    }

    [Fact]
    public async Task A_failed_rank_read_still_answers_both_routes()
    {
        await using var factory = new ApiTestFactory();
        factory.SleeperProvider.DefenseRanks = _ => throw new HttpRequestException("down");
        const string Expected = """{"state":"unknown","reason":"readFailed"}""";

        Assert.Equal(Expected, Defense(await RosterPlayerAsync(factory)));
        Assert.Equal(Expected, Defense(await StarterAsync(factory)));
    }

    [Fact]
    public async Task A_provider_with_no_ranks_sends_null()
    {
        await using var factory = new ApiTestFactory();

        Assert.Equal("null", Defense(await RosterPlayerAsync(factory)));
    }

    // ESPN's real reader and HTTP client registration, over stubs.
    private static ApiTestFactory EspnFactory()
    {
        var factory = new ApiTestFactory
        {
            EspnEnabled = true,
            EspnSchedule = new EspnScheduleStub { Json = Schedule },
            EspnRosters =
            [
                new EspnTeamRoster
                {
                    TeamId = "1",
                    TeamName = "Team 1",
                    Players = [new EspnRosterPlayer { EspnId = "111" }],
                },
            ],
        };
        factory.SleeperApi.State =
            """{ "season_type":"regular", "week":9, "leg":9, "season":"2026", "league_season":"2026" }""";
        return factory;
    }

    [Fact]
    public async Task A_down_ESPN_ratings_read_is_asked_once_without_retries_or_a_breaker()
    {
        await using var factory = EspnFactory();
        factory.EspnRanks.Status = HttpStatusCode.ServiceUnavailable;

        for (var i = 0; i < 6; i++)
            Assert.Contains("readFailed", Defense(await RosterPlayerAsync(factory, "espn")));

        Assert.Equal(1, factory.EspnRanks.Requests);
    }

    [Fact]
    public async Task An_ESPN_league_reads_its_rank_from_ESPN()
    {
        await using var factory = EspnFactory();
        var teams = """{ "6": { "average": 12.5, "rank": 28 }, "25": { "rank": 3 } }""";
        var tables = string.Join(
            ',',
            new[] { 1, 2, 3, 4, 5, 16 }.Select(id => $$"""
                "{{id}}": { "ratingsByOpponent": {{teams}} }
                """
            )
        );
        factory.EspnRanks.Json =
            $$"""{ "positionAgainstOpponent": { "positionalRatings": { {{tables}} } } }""";

        Assert.Equal(
            """{"state":"known","value":{"opponent":"DAL","rank":28,"pointsAllowed":12.5,"averagePointsAllowed":null}}""",
            Defense(await RosterPlayerAsync(factory, "espn"))
        );
    }
}
