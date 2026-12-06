using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Players;

namespace FantasyFootball.Api.Tests;

// Bye weeks (#36, GLOSSARY.md "Bye week") reach player detail as ByeWeek and the roster as
// ByeThisWeek. The test catalog has p1 on SF and p2 on MIN; ESPN's schedule gives SF a bye in week
// 9 and MIN one in week 11, and Sleeper's state is regular-season week 9.
public sealed class ByeWeekApiTests
{
    private const string Schedule = """
        { "settings": { "proTeams": [
          { "id": 1, "abbrev": "SF",  "byeWeek": 9,  "proGamesByScoringPeriod": {} },
          { "id": 2, "abbrev": "MIN", "byeWeek": 11, "proGamesByScoringPeriod": {} }
        ] } }
        """;

    private static ApiTestFactory Factory(
        string seasonType = "regular",
        string? schedule = Schedule
    )
    {
        var factory = new ApiTestFactory
        {
            EspnSchedule = new EspnScheduleStub { Json = schedule },
        };
        factory.SleeperApi.State =
            $$"""{ "season_type":"{{seasonType}}", "week":9, "leg":9, "season":"2026", "league_season":"2026" }""";
        return factory;
    }

    private static bool? OnByeOf(JsonElement roster, string playerId) =>
        roster
            .GetProperty("teams")[0]
            .GetProperty("players")
            .EnumerateArray()
            .Single(p => p.GetProperty("playerId").GetString() == playerId)
            .TryGetProperty("byeThisWeek", out var flag)
            ? flag.GetBoolean()
            : null;

    [Fact]
    public async Task Player_detail_carries_the_bye_week_of_the_players_team()
    {
        await using var factory = Factory();

        var detail = await factory.CreateClient().GetFromJsonAsync<PlayerDetail>("/api/players/p1");

        Assert.Equal(9, detail?.ByeWeek);
    }

    [Fact]
    public async Task Player_detail_has_no_bye_week_for_a_team_ESPN_does_not_list()
    {
        await using var factory = Factory(schedule: """{ "settings": { "proTeams": [] } }""");

        var res = await factory.CreateClient().GetAsync("/api/players/p1");

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Null((await res.Content.ReadFromJsonAsync<PlayerDetail>())?.ByeWeek);
    }

    [Fact]
    public async Task Player_detail_still_returns_200_without_a_bye_week_when_the_schedule_read_fails()
    {
        await using var factory = Factory(schedule: null); // ESPN answers 404

        var res = await factory.CreateClient().GetAsync("/api/players/p1");

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Null((await res.Content.ReadFromJsonAsync<PlayerDetail>())?.ByeWeek);
    }

    [Fact]
    public async Task Roster_flags_only_the_players_whose_bye_is_this_week()
    {
        await using var factory = Factory();
        factory.SleeperProvider.RosterPlayers.Add(new PlayerDto("p2", "Player Two", "WR", "MIN"));
        factory.SleeperProvider.RosterPlayers.Add(new PlayerDto("p-gone", "Gone", "TE", "FA"));

        var roster = await factory
            .CreateClient()
            .GetFromJsonAsync<JsonElement>("/api/leagues/sleeper/123/roster");

        Assert.True(OnByeOf(roster, "p1")); // SF, bye week 9 = this week
        Assert.Equal(false, OnByeOf(roster, "p2")); // MIN, bye week 11
        Assert.Equal(false, OnByeOf(roster, "p-gone")); // not in the catalog
    }

    [Theory]
    [InlineData("off")]
    [InlineData("pre")]
    [InlineData("post")]
    public async Task Roster_flags_nobody_outside_the_regular_season(string seasonType)
    {
        await using var factory = Factory(seasonType);

        var roster = await factory
            .CreateClient()
            .GetFromJsonAsync<JsonElement>("/api/leagues/sleeper/123/roster");

        Assert.Equal(false, OnByeOf(roster, "p1"));
    }

    [Fact]
    public async Task Roster_still_loads_without_a_flag_when_the_schedule_read_fails()
    {
        await using var factory = Factory(schedule: null);

        var res = await factory.CreateClient().GetAsync("/api/leagues/sleeper/123/roster");

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var roster = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(false, OnByeOf(roster, "p1"));
    }
}
