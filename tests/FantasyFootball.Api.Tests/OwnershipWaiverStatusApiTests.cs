using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FantasyFootball.Application.Ownership;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace FantasyFootball.Api.Tests;

// The detail endpoint's leagueAvailability for players absent from a complete roster: the waiver
// status lookup decides Free agent vs On waivers, and the league's lineup decides No roster slot.
// The fake Sleeper provider rosters p1 in every league; p2 (WR) and k3 (K) are on no team.
public sealed class OwnershipWaiverStatusApiTests
{
    private static readonly DateTimeOffset ClearsAt = new(2026, 12, 7, 8, 0, 0, TimeSpan.Zero);

    private static async Task<(
        HttpStatusCode Status,
        Dictionary<string, string> ByLeague
    )> GetAsync(
        string playerId,
        string[] leagues,
        Action<ApiTestFactory.FakeSleeperProvider>? arrange = null,
        IWaiverStatusLookup? lookup = null
    )
    {
        await using var baseFactory = new ApiTestFactory();
        arrange?.Invoke(baseFactory.SleeperProvider);
        await using var factory = baseFactory.WithWebHostBuilder(b =>
        {
            b.ConfigureAppConfiguration(
                (_, cfg) =>
                    cfg.AddInMemoryCollection(
                        leagues
                            .Select((id, i) => (id, i))
                            .ToDictionary(x => $"Leagues:sleeper:{x.i}", x => (string?)x.id)
                    )
            );
            if (lookup is not null)
                b.ConfigureTestServices(s =>
                {
                    s.RemoveAll<IWaiverStatusLookup>();
                    s.AddSingleton(lookup);
                });
        });

        var response = await factory.CreateClient().GetAsync($"/api/players/{playerId}/ownership");
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var byLeague = body.GetProperty("ownerships")
            .EnumerateArray()
            .ToDictionary(
                e => e.GetProperty("leagueId").GetString()!,
                e => e.GetProperty("leagueAvailability").GetRawText()
            );
        return (response.StatusCode, byLeague);
    }

    [Fact]
    public async Task By_default_a_player_absent_from_a_complete_roster_is_a_free_agent()
    {
        var (_, byLeague) = await GetAsync("p2", ["L1"]);

        Assert.Equal("""{"state":"freeAgent"}""", byLeague["L1"]);
    }

    [Fact]
    public async Task The_waiver_status_lookup_reports_on_waivers_with_or_without_a_clear_time()
    {
        var lookup = new FakeWaiverStatusLookup
        {
            ByLeague =
            {
                ["L-timed"] = new() { ["p2"] = new WaiverStatus.OnWaivers(ClearsAt) },
                ["L-untimed"] = new() { ["p2"] = new WaiverStatus.OnWaivers(null) },
                ["L-free"] = new() { ["p2"] = new WaiverStatus.FreeAgent() },
            },
        };

        var (_, byLeague) = await GetAsync(
            "p2",
            ["L-timed", "L-untimed", "L-free"],
            lookup: lookup
        );

        Assert.Equal(
            """{"state":"onWaivers","waiverClearsAt":"2026-12-07T08:00:00+00:00"}""",
            byLeague["L-timed"]
        );
        Assert.Equal("""{"state":"onWaivers"}""", byLeague["L-untimed"]);
        Assert.Equal("""{"state":"freeAgent"}""", byLeague["L-free"]);
    }

    [Fact]
    public async Task A_waiver_lookup_outage_is_unknown_for_that_league_and_never_fails_the_endpoint()
    {
        var lookup = new FakeWaiverStatusLookup
        {
            Failing = { "L-down" },
            ByLeague = { ["L-up"] = new() { ["p2"] = new WaiverStatus.FreeAgent() } },
        };

        var (status, byLeague) = await GetAsync("p2", ["L-down", "L-up"], lookup: lookup);

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal(
            """{"state":"unknown","reason":"waiverStatusUnavailable"}""",
            byLeague["L-down"]
        );
        Assert.Equal("""{"state":"freeAgent"}""", byLeague["L-up"]);
    }

    [Fact]
    public async Task A_player_the_lookup_has_no_answer_for_is_unknown_never_a_free_agent()
    {
        var (_, byLeague) = await GetAsync("p2", ["L1"], lookup: new FakeWaiverStatusLookup());

        Assert.Equal("""{"state":"unknown","reason":"waiverStatusUnavailable"}""", byLeague["L1"]);
    }

    [Fact]
    public async Task A_kicker_has_no_roster_slot_only_where_the_lineup_is_known_to_lack_one()
    {
        var (_, byLeague) = await GetAsync(
            "k3",
            ["L-no-k", "L-k", "L-unknown"],
            sleeper =>
            {
                sleeper.LineupPositions["L-no-k"] = Positions("QB", "RB", "WR", "TE", "DEF");
                sleeper.LineupPositions["L-k"] = Positions("QB", "RB", "WR", "TE", "K");
            }
        );

        Assert.Equal("""{"state":"noRosterSlot"}""", byLeague["L-no-k"]);
        Assert.Equal("""{"state":"freeAgent"}""", byLeague["L-k"]);
        Assert.Equal("""{"state":"freeAgent"}""", byLeague["L-unknown"]);
    }

    [Fact]
    public async Task A_rostered_player_stays_owned_even_where_the_lineup_lacks_its_position()
    {
        var (_, byLeague) = await GetAsync(
            "p1",
            ["L-no-rb"],
            sleeper => sleeper.LineupPositions["L-no-rb"] = Positions("QB", "WR")
        );

        Assert.Equal("""{"state":"owned"}""", byLeague["L-no-rb"]);
    }

    [Fact]
    public async Task No_roster_slot_is_not_asked_of_the_waiver_lookup()
    {
        var lookup = new FakeWaiverStatusLookup();

        await GetAsync(
            "k3",
            ["L-no-k"],
            sleeper => sleeper.LineupPositions["L-no-k"] = Positions("QB"),
            lookup
        );

        // Other leagues from appsettings may still be asked; this one never is.
        Assert.DoesNotContain(lookup.Asked, asked => asked.LeagueId == "L-no-k");
    }

    private static HashSet<string> Positions(params string[] positions) =>
        new(positions, StringComparer.Ordinal);
}

/// <summary>A waiver status lookup answering from fixed per-league statuses.</summary>
internal sealed class FakeWaiverStatusLookup : IWaiverStatusLookup
{
    public Dictionary<string, Dictionary<string, WaiverStatus>> ByLeague { get; } =
        new(StringComparer.Ordinal);

    public HashSet<string> Failing { get; } = new(StringComparer.Ordinal);

    public List<(string LeagueId, string PlayerId)> Asked { get; } = [];

    public Task<IReadOnlyDictionary<string, WaiverStatus>> GetAsync(
        string provider,
        string leagueId,
        IReadOnlyCollection<string> playerIds,
        CancellationToken ct = default
    )
    {
        lock (Asked)
            Asked.AddRange(playerIds.Select(id => (leagueId, id)));
        if (Failing.Contains(leagueId))
            throw new HttpRequestException($"waiver status unavailable for {leagueId}");
        IReadOnlyDictionary<string, WaiverStatus> statuses =
            ByLeague.GetValueOrDefault(leagueId) ?? new Dictionary<string, WaiverStatus>();
        return Task.FromResult(statuses);
    }
}
