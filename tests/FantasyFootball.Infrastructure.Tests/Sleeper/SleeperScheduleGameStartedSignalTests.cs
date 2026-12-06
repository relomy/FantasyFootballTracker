using System.Net;
using FantasyFootball.Application.Ownership;
using FantasyFootball.Infrastructure.Providers.Sleeper;
using Microsoft.Extensions.Logging.Abstractions;
using static FantasyFootball.Infrastructure.Tests.Sleeper.SleeperFixture;

namespace FantasyFootball.Infrastructure.Tests.Sleeper;

// The game-started fallback from Sleeper's undocumented schedule feed, shaped like the live one
// (wiki issue172-pr3-sleeper-evidence): a list of { status, date, home, week, game_id, away }.
public sealed class SleeperScheduleGameStartedSignalTests : IDisposable
{
    private const string Schedule = "schedule/nfl/regular/2026";

    private const string Week13 = """
        [
          { "status":"complete", "date":"2026-11-26", "home":"NYJ", "away":"BUF", "week":12, "game_id":"1" },
          { "status":"complete", "date":"2026-12-03", "home":"DET", "away":"MIN", "week":13, "game_id":"2" },
          { "status":"in_game", "date":"2026-12-06", "home":"SF", "away":"SEA", "week":13, "game_id":"3" },
          { "status":"pre_game", "date":"2026-12-06", "home":"KC", "away":"LV", "week":13, "game_id":"4" },
          { "status":"delayed", "date":"2026-12-06", "home":"NYG", "away":"PHI", "week":13, "game_id":"5" }
        ]
        """;

    private readonly SleeperFixture _sleeper = new();

    public SleeperScheduleGameStartedSignalTests() => _sleeper.Stub.AddJson(Schedule, Week13);

    public void Dispose() => _sleeper.Dispose();

    private SleeperScheduleGameStartedSignal Signal() =>
        new(
            _sleeper.Reader,
            new TeamCatalog(
                new()
                {
                    ["det"] = "DET",
                    ["min"] = "MIN",
                    ["sf"] = "SF",
                    ["kc"] = "KC",
                    ["nyg"] = "NYG",
                    ["nyj"] = "NYJ",
                    ["no-team"] = "FA",
                }
            ),
            NullLogger<SleeperScheduleGameStartedSignal>.Instance
        );

    [Fact]
    public async Task Answers_from_this_weeks_game_status()
    {
        var started = await Signal()
            .HasStartedAsync(["det", "min", "sf", "kc", "nyg", "nyj", "no-team", "ghost"]);

        Assert.Equal(GameStart.Started, started["det"]); // complete
        Assert.Equal(GameStart.Started, started["min"]);
        Assert.Equal(GameStart.Started, started["sf"]); // in progress
        Assert.Equal(GameStart.NotStarted, started["kc"]); // pre_game
        Assert.Equal(GameStart.Unknown, started["nyg"]); // a status never seen
        Assert.Equal(GameStart.NotStarted, started["nyj"]); // a bye: last week's game is past
        Assert.Equal(GameStart.NotStarted, started["no-team"]);
        Assert.Equal(GameStart.Unknown, started["ghost"]); // not in the catalog
    }

    [Theory]
    [InlineData("off")]
    [InlineData("pre")]
    [InlineData("post")]
    public async Task Outside_the_regular_season_every_player_is_unknown(string seasonType)
    {
        _sleeper.ServeState(seasonType);

        var started = await Signal().HasStartedAsync(["det", "kc"]);

        Assert.All(started.Values, s => Assert.Equal(GameStart.Unknown, s));
        Assert.Equal(0, _sleeper.Requests(Schedule));
    }

    [Fact]
    public async Task A_week_the_feed_lists_no_games_for_is_unknown()
    {
        _sleeper.ServeState(week: 14);

        var started = await Signal().HasStartedAsync(["kc", "nyj"]);

        Assert.All(started.Values, s => Assert.Equal(GameStart.Unknown, s));
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task A_failed_read_is_unknown_rather_than_a_failure(HttpStatusCode status)
    {
        _sleeper.Fail(Schedule, status);

        var started = await Signal().HasStartedAsync(["det"]);

        Assert.Equal(GameStart.Unknown, started["det"]);
    }

    [Fact]
    public async Task Cancellation_propagates()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            Signal().HasStartedAsync(["det"], cts.Token)
        );
    }

    [Theory]
    [InlineData(6, 59, 1)] // a game day (Eastern): a minute
    [InlineData(6, 61, 2)]
    [InlineData(5, 59 * 60, 1)] // no game that day: an hour
    [InlineData(5, 61 * 60, 2)]
    public async Task The_feed_is_kept_a_minute_on_a_game_day_and_an_hour_otherwise(
        int day,
        int seconds,
        int reads
    )
    {
        _sleeper.Clock.Now = Pt(12, day, 9);
        var signal = Signal();

        await signal.HasStartedAsync(["kc"]);
        _sleeper.Clock.Now += TimeSpan.FromSeconds(seconds);
        await signal.HasStartedAsync(["kc"]);

        Assert.Equal(reads, _sleeper.Requests(Schedule));
    }
}
