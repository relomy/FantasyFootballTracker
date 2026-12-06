using System.Net;
using FantasyFootball.Application.Ownership;
using FantasyFootball.Infrastructure.Providers.Espn;

namespace FantasyFootball.Infrastructure.Tests;

// How long one league's pool read is reused, through the waiver status lookup.
public sealed class EspnPlayerPoolCachingTests : IDisposable
{
    private readonly EspnPlayerPoolFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    private EspnWaiverStatusLookup Lookup() => new(_fixture.CreatePool());

    private int Calls => _fixture.Stub.RequestedPaths.Count;

    [Fact]
    public async Task A_leagues_pool_is_read_once_and_kept_for_five_minutes()
    {
        _fixture.ServeKona("L1", EspnPlayerPoolFixture.Kona);

        await Lookup().GetAsync("L1", ["c1001"]);
        _fixture.Clock.Advance(TimeSpan.FromMinutes(4));
        // Other players come from the same read.
        var statuses = await Lookup().GetAsync("L1", ["c1003", "c-none"]);
        Assert.Equal(1, Calls);
        Assert.Equal(new WaiverStatus.FreeAgent(), statuses["c1003"]);

        _fixture.Clock.Advance(TimeSpan.FromMinutes(2));
        await Lookup().GetAsync("L1", ["c1001"]);
        Assert.Equal(2, Calls);
    }

    [Fact]
    public async Task Asking_for_no_players_reads_nothing()
    {
        _fixture.ServeKona("L1", EspnPlayerPoolFixture.Kona);

        Assert.Empty(await Lookup().GetAsync("L1", []));
        Assert.Equal(0, Calls);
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
