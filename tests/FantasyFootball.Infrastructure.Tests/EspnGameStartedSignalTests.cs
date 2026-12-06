using System.Net;
using FantasyFootball.Application.Ownership;
using FantasyFootball.Infrastructure.Providers.Espn;

namespace FantasyFootball.Infrastructure.Tests;

// Whether a player's NFL game has started, from the lock flags on a configured ESPN league's free
// agents and players on waivers (Fixtures/espn-kona-player-info.json). A player ESPN rosters in
// that league is not in the read, so another league or "unknown" answers for them.
public sealed class EspnGameStartedSignalTests : IDisposable
{
    private readonly EspnPlayerPoolFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    private EspnGameStartedSignal Signal(params string[] espnLeagues) =>
        new(_fixture.CreatePool(), EspnPlayerPoolFixture.Leagues(espnLeagues));

    [Fact]
    public async Task Both_lock_flags_mean_started_neither_means_not_started_a_split_is_unknown()
    {
        _fixture.ServeKona("E1", EspnPlayerPoolFixture.Kona);

        var started = await Signal("E1")
            .HasStartedAsync(["c1001", "c1003", "c1005", "c1006", "c1004", "c-none"]);

        Assert.Equal(GameStart.Started, started["c1001"]);
        Assert.Equal(GameStart.NotStarted, started["c1003"]);
        Assert.Equal(GameStart.Unknown, started["c1005"]);
        // Mapped by name: a player without an ESPN id still gets an answer.
        Assert.Equal(GameStart.NotStarted, started["c1006"]);
        // ONTEAM in E1, and not listed at all.
        Assert.Equal(GameStart.Unknown, started["c1004"]);
        Assert.Equal(GameStart.Unknown, started["c-none"]);
    }

    [Fact]
    public async Task A_failing_league_falls_through_to_the_next_espn_league()
    {
        _fixture.ServeKona("E1", "{}", HttpStatusCode.Unauthorized);
        _fixture.ServeKona("E2", EspnPlayerPoolFixture.Kona);

        var started = await Signal("E1", "E2").HasStartedAsync(["c1001"]);

        Assert.Equal(GameStart.Started, started["c1001"]);
    }

    [Fact]
    public async Task Once_every_player_is_answered_the_next_league_is_not_read()
    {
        _fixture.ServeKona("E1", EspnPlayerPoolFixture.Kona);
        _fixture.ServeKona("E2", EspnPlayerPoolFixture.Kona);

        await Signal("E1", "E2").HasStartedAsync(["c1001", "c1003"]);

        Assert.Single(_fixture.Stub.RequestedPaths);
    }

    [Fact]
    public async Task Every_league_failing_is_unknown()
    {
        _fixture.ServeKona("E1", "{}", HttpStatusCode.Unauthorized);

        var started = await Signal("E1").HasStartedAsync(["c1001"]);

        Assert.Equal(GameStart.Unknown, started["c1001"]);
    }

    [Fact]
    public async Task No_configured_espn_league_is_unknown_without_a_call()
    {
        var started = await Signal().HasStartedAsync(["c1001"]);

        Assert.Equal(GameStart.Unknown, started["c1001"]);
        Assert.Empty(_fixture.Stub.RequestedPaths);
    }

    [Fact]
    public async Task Cancellation_propagates()
    {
        _fixture.ServeKona("E1", EspnPlayerPoolFixture.Kona);
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            Signal("E1").HasStartedAsync(["c1001"], cts.Token)
        );
    }
}
