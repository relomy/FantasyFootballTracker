using System.Net;
using FantasyFootball.Application.Ownership;
using FantasyFootball.Infrastructure.Providers.Sleeper;
using Microsoft.Extensions.Logging.Abstractions;
using static FantasyFootball.Infrastructure.Tests.Sleeper.SleeperFixture;

namespace FantasyFootball.Infrastructure.Tests.Sleeper;

// What the Sleeper lookup reads and keeps, and how it fails. The rules themselves are in
// SleeperWaiverStatusTableTests.
public sealed class SleeperWaiverStatusLookupTests : IDisposable
{
    private readonly SleeperFixture _sleeper = new();

    public SleeperWaiverStatusLookupTests()
    {
        _sleeper.ServeLeague(daily: 1, mask: 1364);
        _sleeper.ServeEmptyRounds(1, 12, 13);
        _sleeper.Games.Answers["p"] = GameStart.NotStarted;
        _sleeper.Clock.Now = Pt(12, 5, 12); // Saturday, a free-agent day
    }

    public void Dispose() => _sleeper.Dispose();

    [Fact]
    public async Task In_season_it_reads_the_current_and_previous_round()
    {
        await _sleeper.Lookup().GetAsync(League, ["p"]);

        Assert.Equal(1, _sleeper.Requests("v1/league/L1/transactions/13"));
        Assert.Equal(1, _sleeper.Requests("v1/league/L1/transactions/12"));
        Assert.Equal(0, _sleeper.Requests("v1/league/L1/transactions/1"));
    }

    [Fact]
    public async Task Off_season_it_also_reads_round_one_and_never_asks_about_games()
    {
        _sleeper.ServeState("off");

        var statuses = await _sleeper.Lookup().GetAsync(League, ["p"]);

        Assert.Equal(1, _sleeper.Requests("v1/league/L1/transactions/1"));
        Assert.Equal(0, _sleeper.Games.Calls);
        Assert.Equal(new WaiverStatus.FreeAgent(), statuses["p"]);
    }

    [Fact]
    public async Task Settings_are_kept_an_hour_and_transactions_five_minutes()
    {
        var lookup = _sleeper.Lookup();
        await lookup.GetAsync(League, ["p"]);
        _sleeper.Clock.Now += TimeSpan.FromMinutes(4);
        await lookup.GetAsync(League, ["p"]);
        _sleeper.Clock.Now += TimeSpan.FromMinutes(2);
        await lookup.GetAsync(League, ["p"]);

        Assert.Equal(2, _sleeper.Requests("v1/league/L1/transactions/13"));
        Assert.Equal(1, _sleeper.Requests("v1/league/L1"));

        _sleeper.Clock.Now += TimeSpan.FromMinutes(55);
        await lookup.GetAsync(League, ["p"]);
        Assert.Equal(2, _sleeper.Requests("v1/league/L1"));
    }

    [Fact]
    public async Task The_transactions_are_shared_with_the_waiver_list()
    {
        await _sleeper.Lookup().GetAsync(League, ["p"]);
        var provider = new SleeperProvider(
            _sleeper.Api,
            _sleeper.Reader,
            new TeamCatalog([]),
            NullLogger<SleeperProvider>.Instance
        );
        _sleeper.Stub.AddJson("v1/league/L1/users", "[]");
        _sleeper.Stub.AddJson("v1/league/L1/rosters", "[]");
        _sleeper.ServeEmptyRounds(11);

        await provider.GetWaiversAsync(League);

        Assert.Equal(1, _sleeper.Requests("v1/league/L1/transactions/13"));
        Assert.Equal(1, _sleeper.Requests("v1/league/L1/transactions/12"));
    }

    [Theory]
    [InlineData(null, 1364, 0)] // daily_waivers missing
    [InlineData(1, null, 0)] // daily league without its calendar
    [InlineData(1, 1364, 24)] // an hour that is not one
    [InlineData(7, 1364, 0)] // a daily_waivers value never seen
    public async Task Settings_it_cannot_decode_answer_no_player(int? daily, int? mask, int? hour)
    {
        _sleeper.ServeLeague(daily, mask, hour);

        Assert.Empty(await _sleeper.Lookup().GetAsync(League, ["p"]));
    }

    [Fact]
    public async Task A_league_sleeper_does_not_know_answers_no_player()
    {
        _sleeper.Fail("v1/league/L1", HttpStatusCode.NotFound);

        Assert.Empty(await _sleeper.Lookup().GetAsync(League, ["p"]));
    }

    [Fact]
    public async Task A_league_sleeper_does_not_know_is_asked_again_after_five_minutes()
    {
        _sleeper.Fail("v1/league/L1", HttpStatusCode.NotFound);
        var lookup = _sleeper.Lookup();
        await lookup.GetAsync(League, ["p"]);
        _sleeper.Clock.Now += TimeSpan.FromMinutes(4);
        await lookup.GetAsync(League, ["p"]);
        Assert.Equal(1, _sleeper.Requests("v1/league/L1"));

        _sleeper.Clock.Now += TimeSpan.FromMinutes(2);
        await lookup.GetAsync(League, ["p"]);
        Assert.Equal(2, _sleeper.Requests("v1/league/L1"));
    }

    [Fact]
    public async Task A_schedule_it_cannot_read_leaves_the_game_lock_unknown()
    {
        _sleeper.FailSchedule(HttpStatusCode.InternalServerError);

        Assert.Empty(await _sleeper.Lookup().GetAsync(League, ["p"]));
    }

    [Fact]
    public async Task A_schedule_it_cannot_read_still_holds_a_release_on_waivers()
    {
        _sleeper.ServeRound(13, Move.Drop("p", 1, Pt(12, 3, 10)));
        _sleeper.FailSchedule(HttpStatusCode.InternalServerError);

        var statuses = await _sleeper.Lookup().GetAsync(League, ["p"]);

        // On waivers, though the lock (and so the clear time) is unknown.
        Assert.Equal(new WaiverStatus.OnWaivers(null), statuses["p"]);
    }

    [Fact]
    public async Task A_schedule_outage_is_fetched_once_for_the_signal_and_the_lookup()
    {
        _sleeper.FailSchedule(HttpStatusCode.InternalServerError);
        var lookup = new SleeperWaiverStatusLookup(
            _sleeper.Reader,
            new SleeperScheduleGameStartedSignal(
                _sleeper.Reader,
                new TeamCatalog(_sleeper.Teams),
                NullLogger<SleeperScheduleGameStartedSignal>.Instance
            ),
            new TeamCatalog(_sleeper.Teams),
            _sleeper.Clock,
            NullLogger<SleeperWaiverStatusLookup>.Instance
        );

        await lookup.GetAsync(League, ["p"]);

        Assert.Equal(1, _sleeper.Requests("schedule/nfl/regular/2026"));
    }

    [Fact]
    public async Task A_schedule_outage_is_fetched_again_after_it_has_been_kept_briefly()
    {
        _sleeper.FailSchedule(HttpStatusCode.InternalServerError);
        var lookup = _sleeper.Lookup();
        await lookup.GetAsync(League, ["p"]);
        _sleeper.Clock.Now += SleeperCache.ScheduleFailureFor + TimeSpan.FromSeconds(1);

        await lookup.GetAsync(League, ["p"]);

        Assert.Equal(2, _sleeper.Requests("schedule/nfl/regular/2026"));
    }

    [Fact]
    public async Task A_player_without_a_catalog_row_has_an_unknown_game_lock()
    {
        _sleeper.Teams.Remove("p");

        Assert.Empty(await _sleeper.Lookup().GetAsync(League, ["p"]));
    }

    [Fact]
    public async Task A_round_sleeper_will_not_return_answers_no_player()
    {
        _sleeper.Fail("v1/league/L1/transactions/12", HttpStatusCode.NotFound);

        Assert.Empty(await _sleeper.Lookup().GetAsync(League, ["p"]));
    }

    [Fact]
    public async Task A_failed_read_throws_so_the_snapshot_reads_unknown()
    {
        _sleeper.Fail("v1/league/L1/transactions/13", HttpStatusCode.InternalServerError);

        await Assert.ThrowsAsync<HttpRequestException>(() =>
            _sleeper.Lookup().GetAsync(League, ["p"])
        );
    }

    [Fact]
    public async Task Cancellation_propagates()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            _sleeper.Lookup().GetAsync(League, ["p"], cts.Token)
        );
    }
}
