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

    // The wire form of a Checked value: state, then the value or the reason.
    private static (string State, string? Detail) Wire(JsonElement checkedValue) =>
        checkedValue.GetProperty("state").GetString() == "known"
            ? ("known", checkedValue.GetProperty("value").ToString())
            : ("unknown", checkedValue.GetProperty("reason").GetString());

    private static (string State, string? Detail) ByeOf(JsonElement roster, string playerId) =>
        Wire(
            roster
                .GetProperty("teams")[0]
                .GetProperty("players")
                .EnumerateArray()
                .Single(p => p.GetProperty("playerId").GetString() == playerId)
                .GetProperty("byeThisWeek")
        );

    private static async Task<JsonElement> RosterAsync(ApiTestFactory factory)
    {
        var res = await factory.CreateClient().GetAsync("/api/leagues/sleeper/123/roster");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        return await res.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static async Task<JsonElement> ByeWeekOfAsync(ApiTestFactory factory, string id)
    {
        var res = await factory.CreateClient().GetAsync($"/api/players/{id}");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        return (await res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("byeWeek");
    }

    [Fact]
    public async Task Player_detail_has_the_known_bye_week_of_a_listed_team()
    {
        await using var factory = Factory();

        Assert.Equal(("known", "9"), Wire(await ByeWeekOfAsync(factory, "p1")));
    }

    [Fact]
    public async Task Player_detail_bye_week_is_unknown_for_a_team_ESPN_does_not_list()
    {
        await using var factory = Factory(schedule: """{ "settings": { "proTeams": [] } }""");

        Assert.Equal(("unknown", "teamUnmatched"), Wire(await ByeWeekOfAsync(factory, "p1")));
    }

    [Fact]
    public async Task Player_detail_answers_200_with_an_unknown_bye_week_when_the_schedule_read_fails()
    {
        await using var factory = Factory(schedule: null); // ESPN answers 404

        Assert.Equal(("unknown", "readFailed"), Wire(await ByeWeekOfAsync(factory, "p1")));
    }

    [Fact]
    public async Task Player_detail_has_a_known_null_bye_week_for_a_player_with_no_team()
    {
        await using var factory = Factory();

        Assert.Equal(("known", ""), Wire(await ByeWeekOfAsync(factory, "p8")));
    }

    [Fact]
    public async Task Roster_marks_a_player_on_a_bye_known_true_and_the_rest_known_false()
    {
        await using var factory = Factory();
        factory.SleeperProvider.RosterPlayers.Add(new PlayerDto("p2", "Player Two", "WR", "MIN"));
        factory.SleeperProvider.RosterPlayers.Add(new PlayerDto("p-gone", "Gone", "TE", "FA"));

        var roster = await RosterAsync(factory);

        Assert.Equal(("known", "True"), ByeOf(roster, "p1")); // SF, bye week 9 = this week
        Assert.Equal(("known", "False"), ByeOf(roster, "p2")); // MIN, bye week 11
        Assert.Equal(("known", "False"), ByeOf(roster, "p-gone")); // no team
    }

    [Fact]
    public async Task Roster_bye_is_unknown_for_a_team_missing_from_a_schedule_that_loaded()
    {
        await using var factory = Factory();
        factory.SleeperProvider.RosterPlayers.Add(new PlayerDto("p3", "Player Three", "WR", "ZZZ"));

        var roster = await RosterAsync(factory);

        Assert.Equal(("unknown", "teamUnmatched"), ByeOf(roster, "p3"));
        Assert.Equal(("known", "True"), ByeOf(roster, "p1"));
    }

    [Theory]
    [InlineData("off")]
    [InlineData("pre")]
    [InlineData("post")]
    public async Task Roster_bye_is_known_false_for_everyone_in_the_offseason(string seasonType)
    {
        await using var factory = Factory(seasonType);
        factory.SleeperProvider.RosterPlayers.Add(new PlayerDto("p3", "Player Three", "WR", "ZZZ"));

        var roster = await RosterAsync(factory);

        Assert.Equal(("known", "False"), ByeOf(roster, "p1"));
        Assert.Equal(("known", "False"), ByeOf(roster, "p3"));
    }

    [Fact]
    public async Task Roster_answers_200_with_every_bye_unknown_when_the_schedule_read_fails()
    {
        await using var factory = Factory(schedule: null);
        factory.SleeperProvider.RosterPlayers.Add(new PlayerDto("p2", "Player Two", "WR", "MIN"));

        var roster = await RosterAsync(factory);

        Assert.Equal(("unknown", "readFailed"), ByeOf(roster, "p1"));
        Assert.Equal(("unknown", "readFailed"), ByeOf(roster, "p2"));
        var p1 = roster.GetProperty("teams")[0].GetProperty("players")[0];
        var injury = p1.GetProperty("injuryStatus");
        Assert.Equal("known", injury.GetProperty("state").GetString()); // injuries are untouched
        Assert.Equal("Q", injury.GetProperty("value").GetString());
    }

    [Fact]
    public async Task Roster_answers_502_when_the_provider_roster_fails()
    {
        await using var factory = Factory();
        factory.SleeperProvider.FailingLeagues.Add("123");

        var res = await factory.CreateClient().GetAsync("/api/leagues/sleeper/123/roster");

        Assert.Equal(HttpStatusCode.BadGateway, res.StatusCode);
    }
}
