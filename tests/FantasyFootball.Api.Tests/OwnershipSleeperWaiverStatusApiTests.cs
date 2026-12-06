using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace FantasyFootball.Api.Tests;

// The production Sleeper waiver status lookup and schedule signal behind the detail endpoint,
// reading the stubbed Sleeper API at a fixed time: Saturday Dec 5 2026, 12:00 Pacific, a
// free-agent day in league L1's Mon-Fri daily waivers. p2 (WR, MIN) is on no roster.
public sealed class OwnershipSleeperWaiverStatusApiTests
{
    private static readonly DateTimeOffset Saturday = new(2026, 12, 5, 20, 0, 0, TimeSpan.Zero);

    // Dropped Thursday Dec 3, 10:00 Pacific.
    private const string P2Dropped = """
        [ { "type":"free_agent", "status":"complete", "leg":13, "adds":null, "drops":{ "p2":1 },
            "roster_ids":[1], "created":1796320800000, "status_updated":1796320800000 } ]
        """;

    private static string MinGame(string status) =>
        $$"""[ { "status":"{{status}}", "date":"2026-12-06", "home":"MIN", "away":"GB", "week":13, "game_id":"1" } ]""";

    private static void InSeason(SleeperApiStub sleeper)
    {
        sleeper.State =
            """{ "season_type":"regular", "week":13, "leg":13, "season":"2026", "league_season":"2026" }""";
        sleeper.Settings =
            """{ "waiver_type":2, "waiver_clear_days":2, "waiver_day_of_week":2, "daily_waivers":1, "daily_waivers_hour":0, "daily_waivers_days":1364 }""";
    }

    private static async Task<(HttpStatusCode Status, string L1)> P2InL1Async(
        Action<SleeperApiStub> arrange,
        EspnScheduleStub? espnSchedule = null
    )
    {
        await using var baseFactory = new ApiTestFactory
        {
            EspnSchedule = espnSchedule ?? new EspnScheduleStub(),
        };
        arrange(baseFactory.SleeperApi);
        await using var factory = baseFactory.WithWebHostBuilder(b =>
        {
            b.ConfigureAppConfiguration(
                (_, cfg) =>
                    cfg.AddInMemoryCollection(
                        new Dictionary<string, string?> { ["Leagues:sleeper:0"] = "L1" }
                    )
            );
            b.ConfigureTestServices(s =>
            {
                s.RemoveAll<TimeProvider>();
                s.AddSingleton<TimeProvider>(new FixedClock(Saturday));
            });
        });

        var response = await factory.CreateClient().GetAsync("/api/players/p2/ownership");
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var l1 = body.GetProperty("ownerships")
            .EnumerateArray()
            .Single(e => e.GetProperty("leagueId").GetString() == "L1");
        return (response.StatusCode, l1.GetProperty("leagueAvailability").GetRawText());
    }

    [Fact]
    public async Task A_recent_release_is_on_waivers_until_its_clear_time()
    {
        // Two clear days less the hour lead: due Saturday 09:00, after Saturday's run, so
        // Tuesday's 00:00 run (no runs follow the free-agent Saturday and Sunday).
        var (_, l1) = await P2InL1Async(sleeper =>
        {
            InSeason(sleeper);
            sleeper.Transactions["L1:13"] = P2Dropped;
            sleeper.Schedule = MinGame("pre_game");
        });

        Assert.Equal("""{"state":"onWaivers","waiverClearsAt":"2026-12-08T08:00:00+00:00"}""", l1);
    }

    [Fact]
    public async Task A_started_game_on_a_free_agent_day_locks_until_the_weekly_run()
    {
        // Without ESPN the schedule feed answers: MIN's game is complete.
        var (_, l1) = await P2InL1Async(sleeper =>
        {
            InSeason(sleeper);
            sleeper.Schedule = MinGame("complete");
        });

        Assert.Equal("""{"state":"onWaivers","waiverClearsAt":"2026-12-09T08:00:00+00:00"}""", l1);
    }

    // ESPN's proTeamSchedules_wl, trimmed to MIN's week 13 game, kicked off Saturday 16:00 UTC.
    private const string MinKickedOff = """
        { "settings": { "proTeams": [
          { "id": 16, "abbrev": "Min", "proGamesByScoringPeriod": { "13": [
            { "date": 1796486400000, "homeProTeamId": 16, "awayProTeamId": 9, "scoringPeriodId": 13, "startTimeTBD": false } ] } },
          { "id": 9, "abbrev": "GB", "proGamesByScoringPeriod": {} } ] } }
        """;

    [Fact]
    public async Task A_stale_pre_game_whose_kickoff_has_passed_locks_without_espn_enabled()
    {
        // ESPN is off (Sleeper-only deployment), yet its public schedule guards Sleeper's pre_game.
        var espnSchedule = new EspnScheduleStub { Json = MinKickedOff };
        var (_, l1) = await P2InL1Async(
            sleeper =>
            {
                InSeason(sleeper);
                sleeper.Schedule = MinGame("pre_game");
            },
            espnSchedule
        );

        Assert.Equal("""{"state":"onWaivers","waiverClearsAt":"2026-12-09T08:00:00+00:00"}""", l1);
        Assert.Equal(1, espnSchedule.Requests);
    }

    [Fact]
    public async Task A_failing_schedule_read_is_not_retried_and_leaves_sleepers_answer()
    {
        var espnSchedule = new EspnScheduleStub { Status = HttpStatusCode.ServiceUnavailable };
        var (status, l1) = await P2InL1Async(
            sleeper =>
            {
                InSeason(sleeper);
                sleeper.Schedule = MinGame("pre_game");
            },
            espnSchedule
        );

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("""{"state":"freeAgent"}""", l1);
        Assert.Equal(1, espnSchedule.Requests);
    }

    [Fact]
    public async Task With_no_game_source_a_free_agent_day_is_unknown_never_a_free_agent()
    {
        var (_, l1) = await P2InL1Async(InSeason);

        Assert.Equal("""{"state":"unknown","reason":"waiverStatusUnavailable"}""", l1);
    }

    [Fact]
    public async Task A_sleeper_outage_is_unknown_and_the_endpoint_still_answers()
    {
        var (status, l1) = await P2InL1Async(sleeper =>
        {
            InSeason(sleeper);
            sleeper.Schedule = MinGame("pre_game");
            sleeper.TransactionsStatus = HttpStatusCode.ServiceUnavailable;
        });

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("""{"state":"unknown","reason":"waiverStatusUnavailable"}""", l1);
    }

    [Fact]
    public async Task Off_season_with_weekly_waivers_a_player_on_no_roster_is_a_free_agent()
    {
        var (_, l1) = await P2InL1Async(_ => { });

        Assert.Equal("""{"state":"freeAgent"}""", l1);
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
