using System.Net;
using FantasyFootball.Application.Ownership;
using FantasyFootball.Infrastructure.Providers.Espn;

namespace FantasyFootball.Infrastructure.Tests;

// How long the ESPN player pool keeps each answer, read through the waiver status lookup and the
// game-started signal. Fixture: 1001 is game-locked (started), 1003 is not; 9999 is an ESPN id the
// payload does not return.
public sealed class EspnPlayerPoolCachingTests : IDisposable
{
    private readonly EspnPlayerPoolFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    private EspnWaiverStatusLookup Lookup() => new(_fixture.CreatePool());

    private EspnGameStartedSignal Signal() =>
        new(_fixture.CreatePool(), EspnPlayerPoolFixture.Leagues("L1"));

    private int Calls => _fixture.Stub.RequestedPaths.Count;

    [Fact]
    public async Task A_started_answer_is_kept_for_five_minutes()
    {
        _fixture.ServeKona("L1", EspnPlayerPoolFixture.Kona);

        await Lookup().GetAsync("L1", ["c1001"]);
        _fixture.Clock.Advance(TimeSpan.FromMinutes(4));
        await Lookup().GetAsync("L1", ["c1001"]);
        Assert.Equal(1, Calls);

        _fixture.Clock.Advance(TimeSpan.FromMinutes(2));
        await Lookup().GetAsync("L1", ["c1001"]);
        Assert.Equal(2, Calls);
    }

    [Fact]
    public async Task A_not_started_answer_is_kept_for_one_minute_so_kickoff_shows_promptly()
    {
        _fixture.ServeKona("L1", EspnPlayerPoolFixture.Kona);
        Assert.Equal(GameStart.NotStarted, (await Signal().HasStartedAsync(["c1003"]))["c1003"]);

        // Kickoff: ESPN now reports the player locked.
        _fixture.ServeKona(
            "L1",
            EspnPlayerPoolFixture.Kona.Replace(
                "\"id\": 1003,\n      \"onTeamId\": 0,\n      \"status\": \"FREEAGENT\",\n      \"lineupLocked\": false,\n      \"rosterLocked\": false",
                "\"id\": 1003,\n      \"onTeamId\": 0,\n      \"status\": \"WAIVERS\",\n      \"lineupLocked\": true,\n      \"rosterLocked\": true",
                StringComparison.Ordinal
            )
        );
        _fixture.Clock.Advance(TimeSpan.FromSeconds(50));
        Assert.Equal(GameStart.NotStarted, (await Signal().HasStartedAsync(["c1003"]))["c1003"]);

        _fixture.Clock.Advance(TimeSpan.FromSeconds(15));
        Assert.Equal(GameStart.Started, (await Signal().HasStartedAsync(["c1003"]))["c1003"]);
    }

    [Fact]
    public async Task A_player_espn_does_not_return_is_remembered_as_no_answer()
    {
        _fixture.ServeKona("L1", EspnPlayerPoolFixture.Kona);

        await Lookup().GetAsync("L1", ["c9999"]);
        _fixture.Clock.Advance(TimeSpan.FromMinutes(4));
        var statuses = await Lookup().GetAsync("L1", ["c9999"]);

        Assert.Empty(statuses);
        Assert.Equal(1, Calls);
    }

    [Fact]
    public async Task A_failed_league_is_not_asked_again_for_a_minute()
    {
        _fixture.ServeKona("L1", "{}", HttpStatusCode.Unauthorized);

        await Lookup().GetAsync("L1", ["c1001"]);
        _fixture.Clock.Advance(TimeSpan.FromSeconds(50));
        Assert.Empty(await Lookup().GetAsync("L1", ["c1001", "c1003"]));
        Assert.Equal(1, Calls);

        _fixture.ServeKona("L1", EspnPlayerPoolFixture.Kona);
        _fixture.Clock.Advance(TimeSpan.FromSeconds(15));
        var statuses = await Lookup().GetAsync("L1", ["c1001"]);
        Assert.Equal(2, Calls);
        Assert.IsType<WaiverStatus.OnWaivers>(statuses["c1001"]);
    }

    [Fact]
    public async Task A_failure_in_one_league_does_not_hold_back_another()
    {
        _fixture.ServeKona("L1", "{}", HttpStatusCode.Unauthorized);
        _fixture.ServeKona("L2", EspnPlayerPoolFixture.Kona);

        await Lookup().GetAsync("L1", ["c1001"]);
        var statuses = await Lookup().GetAsync("L2", ["c1001"]);

        Assert.IsType<WaiverStatus.OnWaivers>(statuses["c1001"]);
    }

    [Fact]
    public async Task Concurrent_batches_for_one_league_share_one_call()
    {
        _fixture.ServeKona("L1", EspnPlayerPoolFixture.Kona);
        var release = new TaskCompletionSource();
        _fixture.Stub.ResponseGate = release.Task;

        var first = Lookup().GetAsync("L1", ["c1001", "c1003"]);
        var second = Lookup().GetAsync("L1", ["c1003", "c1001"]);
        release.SetResult();
        var answers = await Task.WhenAll(first, second);

        Assert.Equal(1, Calls);
        Assert.All(answers, a => Assert.Equal(2, a.Count));
    }
}
