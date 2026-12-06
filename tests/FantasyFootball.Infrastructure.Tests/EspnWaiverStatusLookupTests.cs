using System.Net;
using System.Text.Json.Nodes;
using FantasyFootball.Application.Ownership;
using FantasyFootball.Infrastructure.Providers.Espn;
using Microsoft.Extensions.Logging;

namespace FantasyFootball.Infrastructure.Tests;

// The ESPN waiver status lookup reads one league's free agents and players on waivers
// (kona_player_info filtered by status; Fixtures/espn-kona-player-info.json, shaped like the live
// payload in the wiki's issue172-pr2-espn-evidence) and maps each entry to a canonical player
// through the ESPN player mapper. EspnPlayerPoolFixture describes the canonical world.
public sealed class EspnWaiverStatusLookupTests : IDisposable
{
    private readonly EspnPlayerPoolFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    private EspnWaiverStatusLookup Lookup(int pageSize = 1000) =>
        new(_fixture.CreatePool(pageSize));

    [Fact]
    public async Task Maps_waivers_with_their_process_date_and_free_agents()
    {
        _fixture.ServeKona("L1", EspnPlayerPoolFixture.Kona);

        var statuses = await Lookup().GetAsync("L1", ["c1001", "c1002", "c1003", "c-dst"]);

        Assert.Equal(
            new WaiverStatus.OnWaivers(new DateTimeOffset(2026, 12, 9, 8, 0, 0, TimeSpan.Zero)),
            statuses["c1001"]
        );
        Assert.Equal(new WaiverStatus.OnWaivers(null), statuses["c1002"]);
        Assert.Equal(new WaiverStatus.FreeAgent(), statuses["c1003"]);
        Assert.Equal(new WaiverStatus.FreeAgent(), statuses["c-dst"]);
    }

    [Fact]
    public async Task Reads_the_leagues_free_agents_and_waivers_by_status_in_one_call()
    {
        _fixture.ServeKona("L1", EspnPlayerPoolFixture.Kona);

        await Lookup().GetAsync("L1", ["c1001", "c1003", "c-none"]);

        var filter = Assert.Single(_fixture.Filters);
        Assert.Equal(
            ["FREEAGENT", "WAIVERS"],
            filter
                .GetProperty("filterStatus")
                .GetProperty("value")
                .EnumerateArray()
                .Select(v => v.GetString())
        );
        Assert.False(filter.TryGetProperty("filterIds", out _));
    }

    [Theory]
    [InlineData(4, new[] { 0, 4, 8 })] // 9 entries: 4, 4, then a short page of 1
    [InlineData(3, new[] { 0, 3, 6, 9 })] // 9 entries: 3, 3, 3, then an empty page
    public async Task Pages_through_the_pool_until_a_short_page(int pageSize, int[] offsets)
    {
        _fixture.ServeKona("L1", EspnPlayerPoolFixture.Kona);

        // c-dst is the last entry, so it only answers if every page was read.
        var statuses = await Lookup(pageSize).GetAsync("L1", ["c1001", "c-dst"]);

        Assert.Equal(offsets, _fixture.Filters.Select(f => f.GetProperty("offset").GetInt32()));
        Assert.All(
            _fixture.Filters,
            f => Assert.Equal(pageSize, f.GetProperty("limit").GetInt32())
        );
        Assert.Equal(2, statuses.Count);
    }

    [Fact]
    public async Task A_player_without_an_espn_id_maps_by_name()
    {
        _fixture.ServeKona("L1", EspnPlayerPoolFixture.Kona);

        var statuses = await Lookup().GetAsync("L1", ["c1006"]);

        Assert.Equal(new WaiverStatus.FreeAgent(), statuses["c1006"]);
    }

    [Fact]
    public async Task A_player_absent_from_the_free_agents_and_waivers_gets_no_answer()
    {
        _fixture.ServeKona("L1", EspnPlayerPoolFixture.Kona);

        // c1004 is ONTEAM in ESPN, c-none is not listed at all: the snapshot reads both Unknown
        // (Waiver status unavailable), never Free agent.
        var statuses = await Lookup().GetAsync("L1", ["c1004", "c-none"]);

        Assert.Empty(statuses);
    }

    [Fact]
    public async Task An_entry_with_any_other_status_gets_no_answer()
    {
        // ESPN ignoring the status filter: the ONTEAM entry comes back, unfiltered.
        _fixture.Stub.AddJson(EspnPlayerPoolFixture.KonaPath("L1"), EspnPlayerPoolFixture.Kona);

        var statuses = await Lookup().GetAsync("L1", ["c1004", "c1003"]);

        Assert.False(statuses.ContainsKey("c1004"));
        Assert.Equal(new WaiverStatus.FreeAgent(), statuses["c1003"]);
    }

    [Fact]
    public async Task A_league_past_the_page_cap_answers_no_player()
    {
        // 11 free agents and waivers one per page: ten full pages and still no short one. An
        // oversized league reads Unknown rather than a partial pool.
        var kona = JsonNode.Parse(EspnPlayerPoolFixture.Kona)!.AsObject();
        var players = kona["players"]!.AsArray();
        var nobody = players.Single(p => p!["id"]!.GetValue<int>() == 1007)!;
        foreach (var id in new[] { 2001, 2002 })
        {
            var filler = nobody.DeepClone();
            filler["id"] = id;
            players.Add(filler);
        }
        _fixture.ServeKona("L1", kona.ToJsonString());

        var statuses = await Lookup(pageSize: 1).GetAsync("L1", ["c1003"]);

        Assert.Empty(statuses);
        Assert.Equal(10, _fixture.Filters.Count);
    }

    [Fact]
    public async Task A_player_two_entries_map_to_gets_no_answer()
    {
        _fixture.ServeKona("L1", EspnPlayerPoolFixture.Kona);

        // ESPN 1008 (crosswalk) and 1009 (name) both map to c-twice, one FREEAGENT, one WAIVERS.
        var statuses = await Lookup().GetAsync("L1", ["c-twice", "c1003"]);

        Assert.False(statuses.ContainsKey("c-twice"));
        Assert.True(statuses.ContainsKey("c1003"));
    }

    [Fact]
    public async Task A_read_learns_nothing_into_the_crosswalk()
    {
        _fixture.ServeKona("L1", EspnPlayerPoolFixture.Kona);

        // c1006 and c-twice map by high-confidence name matches, which a roster read would learn.
        await Lookup().GetAsync("L1", ["c1006"]);

        Assert.Equal(0, _fixture.Crosswalk.LearnCalls);
    }

    [Fact]
    public async Task A_read_logs_one_information_summary_and_each_mapping_at_debug()
    {
        _fixture.ServeKona("L1", EspnPlayerPoolFixture.Kona);

        await Lookup().GetAsync("L1", ["c1001"]);

        var summary = Assert.Single(_fixture.PoolLog.Entries);
        Assert.Equal(LogLevel.Information, summary.Level);
        Assert.Contains(
            "9 entries: 6 mapped by id, 2 by name, 1 unmapped, 1 player claimed twice",
            summary.Message,
            StringComparison.Ordinal
        );
        Assert.NotEmpty(_fixture.MapperLog.Entries);
        Assert.All(_fixture.MapperLog.Entries, e => Assert.Equal(LogLevel.Debug, e.Level));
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
}
