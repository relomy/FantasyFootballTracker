using System.Net;
using System.Text.Json;
using FantasyFootball.Application.Ownership;
using FantasyFootball.Infrastructure.Providers.Espn;
using FantasyFootball.Infrastructure.Providers.Sleeper;
using FantasyFootball.Infrastructure.Tests.Http;
using Microsoft.Extensions.Logging.Abstractions;
using static FantasyFootball.Infrastructure.Tests.Sleeper.SleeperFixture;

namespace FantasyFootball.Infrastructure.Tests.Sleeper;

// The kickoff guard (#199): Sleeper's schedule keeps a game "pre_game" long after it kicks off, so a
// not-started answer is overridden to Started once ESPN's public pro-team schedule
// (settings.proTeams[].proGamesByScoringPeriod, trimmed to its documented shape in EspnSchedule)
// has a final kickoff time that has passed. Week 13 of 2026: KC hosts LAR on Sunday Dec 6, 13:00 ET.
public sealed class SleeperKickoffGuardGameStartedSignalTests : IDisposable
{
    private const string EspnPath = "apis/v3/games/ffl/seasons/2026?view=proTeamSchedules_wl";

    private static readonly DateTimeOffset Sunday1pmEastern = Utc(12, 6, 18);

    private readonly SleeperFixture _sleeper = new();
    private readonly StubHttpMessageHandler _espn = new();
    private readonly HttpClient _espnHttp;

    public SleeperKickoffGuardGameStartedSignalTests()
    {
        _espnHttp = new HttpClient(_espn, disposeHandler: false)
        {
            BaseAddress = new Uri("https://lm-api-reads.fantasy.espn.com/"),
        };
        _espn.AddJson(EspnPath, EspnSchedule(Game(13, "KC", "LAR", Sunday1pmEastern)));
        _sleeper.Games.Answers["p"] = GameStart.NotStarted;
        _sleeper.Clock.Now = Sunday1pmEastern + TimeSpan.FromMinutes(5);
    }

    public void Dispose()
    {
        _espnHttp.Dispose();
        _espn.Dispose();
        _sleeper.Dispose();
    }

    private SleeperKickoffGuardGameStartedSignal Guard(IGameStartedSignal? inner = null) =>
        new(
            inner ?? _sleeper.Games,
            _sleeper.Reader,
            new TeamCatalog(_sleeper.Teams),
            new EspnProTeamScheduleReader(new FakeFactory(_espnHttp), _sleeper.Clock),
            _sleeper.Clock,
            NullLogger<SleeperKickoffGuardGameStartedSignal>.Instance
        );

    private int EspnRequests => _espn.RequestedPaths.Count(p => p == EspnPath);

    [Fact]
    public async Task A_not_started_game_whose_kickoff_has_passed_is_started()
    {
        var started = await Guard().HasStartedAsync(["p"]);

        Assert.Equal(GameStart.Started, started["p"]);
    }

    [Fact]
    public async Task A_stale_pre_game_whose_kickoff_has_passed_puts_the_player_on_waivers_until_the_weekly_run()
    {
        _sleeper.ServeLeague(daily: 1, mask: 1364); // daily waivers Mon-Fri; Sunday is a free-agent day
        _sleeper.ServeEmptyRounds(1, 12, 13);
        var lookup = _sleeper.LookupWith(catalog =>
            Guard(
                new SleeperScheduleGameStartedSignal(
                    _sleeper.Reader,
                    catalog,
                    NullLogger<SleeperScheduleGameStartedSignal>.Instance
                )
            )
        );

        var statuses = await lookup.GetAsync(League, ["p"]);

        Assert.Equal(new WaiverStatus.OnWaivers(Utc(12, 9, 8)), statuses["p"]);
    }

    [Fact]
    public async Task A_kickoff_that_has_not_passed_stays_not_started()
    {
        _sleeper.Clock.Now = Sunday1pmEastern - TimeSpan.FromMinutes(1);

        var started = await Guard().HasStartedAsync(["p"]);

        Assert.Equal(GameStart.NotStarted, started["p"]);
    }

    [Fact]
    public async Task A_kickoff_time_still_to_be_decided_leaves_the_answer_unchanged()
    {
        _espn.AddJson(EspnPath, EspnSchedule(Game(13, "KC", "LAR", Sunday1pmEastern, tbd: true)));

        var started = await Guard().HasStartedAsync(["p"]);

        Assert.Equal(GameStart.NotStarted, started["p"]);
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.NotFound)]
    public async Task A_failed_espn_read_leaves_the_answer_unchanged_and_never_throws(
        HttpStatusCode status
    )
    {
        _espn.AddJson(EspnPath, "{}", status);

        var started = await Guard().HasStartedAsync(["p"]);

        Assert.Equal(GameStart.NotStarted, started["p"]);
    }

    [Fact]
    public async Task An_espn_read_that_times_out_is_a_failure_not_a_cancellation()
    {
        _espn.AddResponder(
            EspnPath,
            _ => throw new TaskCanceledException("Timed out.", new TimeoutException())
        );

        var started = await Guard().HasStartedAsync(["p"]);

        Assert.Equal(GameStart.NotStarted, started["p"]);
    }

    [Fact]
    public async Task A_payload_that_is_not_a_schedule_leaves_the_answer_unchanged()
    {
        _espn.AddJson(EspnPath, "[1, 2]");

        var started = await Guard().HasStartedAsync(["p"]);

        Assert.Equal(GameStart.NotStarted, started["p"]);
    }

    [Fact]
    public async Task A_team_ESPN_does_not_list_this_week_leaves_the_answer_unchanged()
    {
        _sleeper.Teams["bye"] = "NE"; // listed by ESPN, but with no week 13 game
        _sleeper.Teams["stranger"] = "ZZZ"; // not an ESPN team
        _sleeper.Games.Answers["bye"] = GameStart.NotStarted;
        _sleeper.Games.Answers["stranger"] = GameStart.NotStarted;
        _espn.AddJson(
            EspnPath,
            EspnSchedule(
                Game(13, "KC", "LAR", Sunday1pmEastern),
                Game(12, "NE", "MIA", Sunday1pmEastern - TimeSpan.FromDays(7))
            )
        );

        var started = await Guard().HasStartedAsync(["p", "bye", "stranger", "no-row"]);

        Assert.Equal(GameStart.Started, started["p"]);
        Assert.Equal(GameStart.NotStarted, started["bye"]);
        Assert.Equal(GameStart.NotStarted, started["stranger"]);
        Assert.Equal(GameStart.Unknown, started["no-row"]); // not in the catalog
    }

    [Theory]
    [InlineData("WAS", "WSH")]
    [InlineData("WAS", "Wsh")]
    [InlineData("KC", "kc")]
    public async Task Team_codes_join_across_the_two_providers(string sleeper, string espn)
    {
        _sleeper.Teams["p"] = sleeper;
        _espn.AddJson(EspnPath, EspnSchedule(Game(13, espn, "ZZZ", Sunday1pmEastern)));

        var started = await Guard().HasStartedAsync(["p"]);

        Assert.Equal(GameStart.Started, started["p"]);
    }

    [Fact]
    public async Task Only_a_not_started_answer_is_overridden_and_ESPN_is_not_asked_otherwise()
    {
        _sleeper.Teams["live"] = "KC";
        _sleeper.Teams["unsure"] = "KC";
        _sleeper.Games.Answers["live"] = GameStart.Started;
        _sleeper.Games.Answers["unsure"] = GameStart.Unknown;

        var started = await Guard().HasStartedAsync(["live", "unsure"]);

        Assert.Equal(GameStart.Started, started["live"]);
        Assert.Equal(GameStart.Unknown, started["unsure"]);
        Assert.Equal(0, EspnRequests);
    }

    [Theory]
    [InlineData("off")]
    [InlineData("pre")]
    [InlineData("post")]
    public async Task Outside_the_regular_season_nothing_is_overridden(string seasonType)
    {
        _sleeper.ServeState(seasonType);

        var started = await Guard().HasStartedAsync(["p"]);

        Assert.Equal(GameStart.NotStarted, started["p"]);
        Assert.Equal(0, EspnRequests);
    }

    [Fact]
    public async Task The_schedule_is_read_once_an_hour()
    {
        var guard = Guard();

        await guard.HasStartedAsync(["p"]);
        _sleeper.Clock.Now += TimeSpan.FromMinutes(59);
        await guard.HasStartedAsync(["p"]);
        Assert.Equal(1, EspnRequests);

        _sleeper.Clock.Now += TimeSpan.FromMinutes(2);
        await guard.HasStartedAsync(["p"]);
        Assert.Equal(2, EspnRequests);
    }

    [Fact]
    public async Task A_failed_read_is_remembered_for_ten_seconds()
    {
        _espn.AddJson(EspnPath, "{}", HttpStatusCode.InternalServerError);
        var guard = Guard();

        await guard.HasStartedAsync(["p"]);
        _sleeper.Clock.Now += TimeSpan.FromSeconds(9);
        await guard.HasStartedAsync(["p"]);
        Assert.Equal(1, EspnRequests);

        _sleeper.Clock.Now += TimeSpan.FromSeconds(2);
        _espn.AddJson(EspnPath, EspnSchedule(Game(13, "KC", "LAR", Sunday1pmEastern)));
        var started = await guard.HasStartedAsync(["p"]);
        Assert.Equal(2, EspnRequests);
        Assert.Equal(GameStart.Started, started["p"]);
    }

    [Fact]
    public async Task A_read_the_caller_cancels_propagates_and_is_not_remembered()
    {
        using var cts = new CancellationTokenSource();
        _espn.AddResponder(
            EspnPath,
            _ =>
            {
                cts.Cancel();
                throw new OperationCanceledException(cts.Token);
            }
        );
        var guard = Guard();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            guard.HasStartedAsync(["p"], cts.Token)
        );

        _espn.AddJson(EspnPath, EspnSchedule(Game(13, "KC", "LAR", Sunday1pmEastern)));
        var started = await guard.HasStartedAsync(["p"]);
        Assert.Equal(GameStart.Started, started["p"]);
    }

    // ESPN's proTeamSchedules_wl, trimmed to its shape: each team lists its games per scoring period.
    private sealed record EspnGame(
        int Week,
        string Home,
        string Away,
        DateTimeOffset At,
        bool Tbd = false
    );

    private static EspnGame Game(
        int week,
        string home,
        string away,
        DateTimeOffset at,
        bool tbd = false
    ) => new(week, home, away, at, tbd);

    private static string EspnSchedule(params EspnGame[] games)
    {
        var abbrevs = games.SelectMany(g => new[] { g.Home, g.Away }).Distinct().ToList();
        int IdOf(string abbrev) => abbrevs.IndexOf(abbrev) + 1;
        var proTeams = abbrevs.Select(abbrev => new
        {
            abbrev,
            id = IdOf(abbrev),
            byeWeek = 5,
            proGamesByScoringPeriod = games
                .Where(g => g.Home == abbrev || g.Away == abbrev)
                .GroupBy(g => g.Week)
                .ToDictionary(
                    w => w.Key,
                    w =>
                        w.Select(g => new
                        {
                            id = 1000 + g.Week,
                            date = g.At.ToUnixTimeMilliseconds(),
                            homeProTeamId = IdOf(g.Home),
                            awayProTeamId = IdOf(g.Away),
                            scoringPeriodId = g.Week,
                            startTimeTBD = g.Tbd,
                            statsOfficial = false,
                            validForLocking = false,
                        })
                ),
        });
        return JsonSerializer.Serialize(new { settings = new { proTeams } });
    }
}
