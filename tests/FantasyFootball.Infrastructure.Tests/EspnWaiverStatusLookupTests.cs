using System.Net;
using System.Net.Http;
using System.Text.Json;
using FantasyFootball.Application.Ownership;
using FantasyFootball.Infrastructure.Providers.Espn;
using FantasyFootball.Infrastructure.Tests.Http;

namespace FantasyFootball.Infrastructure.Tests;

// The ESPN waiver status lookup reads kona_player_info for the requested players' ESPN ids
// (Fixtures/espn-kona-player-info.json, shaped like the live payload recorded in the wiki's
// issue172-pr2-espn-evidence). Canonical ids c1001.. map to ESPN ids 1001..; "c-none" has none.
public sealed class EspnWaiverStatusLookupTests : IDisposable
{
    private readonly EspnPlayerPoolFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    private EspnWaiverStatusLookup Lookup() => new(_fixture.CreatePool());

    [Fact]
    public async Task Maps_waivers_with_their_process_date_and_free_agents_and_nothing_else()
    {
        _fixture.ServeKona("L1", EspnPlayerPoolFixture.Kona);

        var statuses = await Lookup()
            .GetAsync("L1", ["c1001", "c1002", "c1003", "c1004", "c-dst", "c-none"]);

        Assert.Equal(
            new WaiverStatus.OnWaivers(new DateTimeOffset(2026, 12, 9, 8, 0, 0, TimeSpan.Zero)),
            statuses["c1001"]
        );
        Assert.Equal(new WaiverStatus.OnWaivers(null), statuses["c1002"]);
        Assert.Equal(new WaiverStatus.FreeAgent(), statuses["c1003"]);
        Assert.Equal(new WaiverStatus.FreeAgent(), statuses["c-dst"]);
        // ONTEAM for a player our snapshot has off every roster, and a player with no ESPN id,
        // get no answer, so the snapshot reads them as Unknown (Waiver status unavailable).
        Assert.False(statuses.ContainsKey("c1004"));
        Assert.False(statuses.ContainsKey("c-none"));
    }

    [Fact]
    public async Task Asks_espn_once_per_league_for_exactly_the_players_with_espn_ids()
    {
        _fixture.ServeKona("L1", EspnPlayerPoolFixture.Kona);

        await Lookup().GetAsync("L1", ["c1001", "c1003", "c-none", "c-dst"]);

        var filter = Assert.Single(_fixture.Stub.FantasyFilters);
        var ids = JsonDocument
            .Parse(filter)
            .RootElement.GetProperty("players")
            .GetProperty("filterIds")
            .GetProperty("value")
            .EnumerateArray()
            .Select(v => v.GetInt64())
            .Order();
        Assert.Equal([-16026L, 1001L, 1003L], ids);
    }

    [Fact]
    public async Task Answers_from_the_cache_for_five_minutes_then_asks_again()
    {
        _fixture.ServeKona("L1", EspnPlayerPoolFixture.Kona);
        var lookup = Lookup();

        await lookup.GetAsync("L1", ["c1001", "c1003"]);
        _fixture.Clock.Advance(TimeSpan.FromMinutes(4));
        var cached = await lookup.GetAsync("L1", ["c1003", "c1001"]);
        Assert.Single(_fixture.Stub.FantasyFilters);
        Assert.Equal(new WaiverStatus.FreeAgent(), cached["c1003"]);

        _fixture.Clock.Advance(TimeSpan.FromMinutes(2));
        await lookup.GetAsync("L1", ["c1001", "c1003"]);
        Assert.Equal(2, _fixture.Stub.FantasyFilters.Count);
    }

    [Fact]
    public async Task Only_players_missing_from_the_cache_are_asked_for()
    {
        _fixture.ServeKona("L1", EspnPlayerPoolFixture.Kona);
        var lookup = Lookup();

        await lookup.GetAsync("L1", ["c1001"]);
        await lookup.GetAsync("L1", ["c1001", "c1003"]);

        Assert.Equal(2, _fixture.Stub.FantasyFilters.Count);
        Assert.DoesNotContain("1001", _fixture.Stub.FantasyFilters[1]);
        Assert.Contains("1003", _fixture.Stub.FantasyFilters[1]);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task A_failed_call_answers_no_player_rather_than_throwing(HttpStatusCode status)
    {
        _fixture.ServeKona("L1", """{ "messages": ["denied"] }""", status);

        var statuses = await Lookup().GetAsync("L1", ["c1001", "c1003"]);

        Assert.Empty(statuses);
    }

    [Fact]
    public async Task A_malformed_payload_answers_no_player()
    {
        _fixture.ServeKona("L1", """{ "players": "nope" }""");

        var statuses = await Lookup().GetAsync("L1", ["c1001"]);

        Assert.Empty(statuses);
    }

    [Fact]
    public async Task Cancellation_propagates()
    {
        _fixture.ServeKona("L1", EspnPlayerPoolFixture.Kona);
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            Lookup().GetAsync("L1", ["c1001"], cts.Token)
        );
    }

    [Fact]
    public async Task Players_without_espn_ids_make_no_call()
    {
        var statuses = await Lookup().GetAsync("L1", ["c-none"]);

        Assert.Empty(statuses);
        Assert.Empty(_fixture.Stub.RequestedPaths);
    }
}
