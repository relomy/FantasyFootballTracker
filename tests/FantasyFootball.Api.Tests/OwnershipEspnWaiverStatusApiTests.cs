using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FantasyFootball.Application.Abstractions;
using FantasyFootball.Application.Ownership;
using FantasyFootball.Infrastructure.Providers.Espn;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FantasyFootball.Api.Tests;

// ESPN leagues take each absent player's League availability from ESPN's own waiver status,
// through ESPN's production registrations over the stubbed "espn" HTTP client. ESPN's free agents
// and players on waivers map to canonical players through the catalog crosswalk (222 → p2, the
// D/ST -16034 → the HOU defense) or, for k3 who has no ESPN id in the catalog, by name.
// An ESPN league E1 rosters p1; the Sleeper league S1 keeps the Free agent default until #172's
// Sleeper lookup lands.
public sealed class OwnershipEspnWaiverStatusApiTests
{
    private static readonly long ClearsAtMs = new DateTimeOffset(
        2026,
        12,
        9,
        8,
        0,
        0,
        TimeSpan.Zero
    ).ToUnixTimeMilliseconds();

    private static ApiTestFactory EspnFactory() =>
        new()
        {
            EspnEnabled = true,
            EspnRosters =
            [
                new EspnTeamRoster
                {
                    TeamId = "1",
                    TeamName = "Team 1",
                    Players =
                    {
                        new EspnRosterPlayer { EspnId = "111", FullName = "Player One" },
                    },
                },
            ],
        };

    private static WebApplicationFactory<Program> WithLeagues(ApiTestFactory baseFactory) =>
        baseFactory.WithWebHostBuilder(b =>
            b.ConfigureAppConfiguration(
                (_, cfg) =>
                    cfg.AddInMemoryCollection(
                        new Dictionary<string, string?>
                        {
                            ["Leagues:espn:0"] = "E1",
                            ["Leagues:sleeper:0"] = "S1",
                        }
                    )
            )
        );

    private static async Task<(
        HttpStatusCode Status,
        Dictionary<string, string> ByLeague
    )> ReadAsync(WebApplicationFactory<Program> factory, string playerId)
    {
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

    private static async Task<(
        HttpStatusCode Status,
        Dictionary<string, string> ByLeague
    )> GetAsync(string playerId, Action<ApiTestFactory> arrange)
    {
        await using var baseFactory = EspnFactory();
        arrange(baseFactory);
        await using var factory = WithLeagues(baseFactory);
        return await ReadAsync(factory, playerId);
    }

    // ESPN's player details for each id the tests use: name, position id, pro team id.
    private static readonly Dictionary<long, EspnPoolPlayerInfo> Details = new()
    {
        [222] = new EspnPoolPlayerInfo
        {
            FullName = "Player Two",
            DefaultPositionId = 3,
            ProTeamId = 16,
        },
        [333] = new EspnPoolPlayerInfo
        {
            FullName = "Kicker Three",
            DefaultPositionId = 5,
            ProTeamId = 12,
        },
        [-16034] = new EspnPoolPlayerInfo
        {
            FullName = "Texans D/ST",
            DefaultPositionId = 16,
            ProTeamId = 34,
        },
    };

    private static EspnPoolPlayer Entry(long id, string status, long? processDate = null) =>
        new()
        {
            Id = id,
            Status = status,
            WaiverProcessDate = processDate,
            Player = Details[id],
        };

    [Fact]
    public async Task An_espn_waivers_player_is_on_waivers_until_espns_process_date()
    {
        var (_, byLeague) = await GetAsync(
            "p2",
            f => f.EspnPoolEntries.Add(Entry(222, "WAIVERS", ClearsAtMs))
        );

        Assert.Equal(
            """{"state":"onWaivers","waiverClearsAt":"2026-12-09T08:00:00+00:00"}""",
            byLeague["E1"]
        );
        Assert.Equal("""{"state":"freeAgent"}""", byLeague["S1"]);
    }

    [Fact]
    public async Task An_espn_free_agent_is_a_free_agent()
    {
        var (_, byLeague) = await GetAsync(
            "p2",
            f => f.EspnPoolEntries.Add(Entry(222, "FREEAGENT"))
        );

        Assert.Equal("""{"state":"freeAgent"}""", byLeague["E1"]);
    }

    [Fact]
    public async Task A_player_without_an_espn_id_takes_espns_status_by_name_without_learning_it()
    {
        await using var baseFactory = EspnFactory();
        baseFactory.EspnPoolEntries.Add(Entry(333, "WAIVERS", ClearsAtMs));
        await using var factory = WithLeagues(baseFactory);

        var (_, byLeague) = await ReadAsync(factory, "k3");

        Assert.Equal(
            """{"state":"onWaivers","waiverClearsAt":"2026-12-09T08:00:00+00:00"}""",
            byLeague["E1"]
        );
        // The read-only lookup leaves the crosswalk store as it found it.
        var crosswalk = factory.Services.GetRequiredService<IPlayerIdCrosswalk>();
        Assert.Null(crosswalk.MapEspnToInternal("333"));
    }

    [Fact]
    public async Task Espn_saying_on_team_for_a_player_absent_from_our_roster_is_unknown()
    {
        var (_, byLeague) = await GetAsync("p2", f => f.EspnPoolEntries.Add(Entry(222, "ONTEAM")));

        Assert.Equal("""{"state":"unknown","reason":"waiverStatusUnavailable"}""", byLeague["E1"]);
    }

    [Fact]
    public async Task A_player_espn_does_not_list_is_unknown_in_espn_leagues()
    {
        var (_, byLeague) = await GetAsync(
            "k3",
            f => f.EspnPoolEntries.Add(Entry(222, "FREEAGENT"))
        );

        Assert.Equal("""{"state":"unknown","reason":"waiverStatusUnavailable"}""", byLeague["E1"]);
        Assert.Equal("""{"state":"freeAgent"}""", byLeague["S1"]);
    }

    [Fact]
    public async Task An_espn_player_pool_outage_is_unknown_and_the_endpoint_still_answers()
    {
        var (status, byLeague) = await GetAsync(
            "p2",
            f => f.EspnPoolStatus = HttpStatusCode.Unauthorized
        );

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("""{"state":"unknown","reason":"waiverStatusUnavailable"}""", byLeague["E1"]);
    }

    [Fact]
    public async Task A_failed_espn_read_is_not_retried_on_the_next_request()
    {
        await using var baseFactory = EspnFactory();
        baseFactory.EspnPoolStatus = HttpStatusCode.Unauthorized;
        await using var factory = WithLeagues(baseFactory);

        await ReadAsync(factory, "p2");
        var (status, byLeague) = await ReadAsync(factory, "p2");

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("""{"state":"unknown","reason":"waiverStatusUnavailable"}""", byLeague["E1"]);
        Assert.Equal(1, baseFactory.EspnPoolReads);
    }

    [Fact]
    public async Task A_defense_takes_espns_dst_status_through_its_nfl_team()
    {
        var (_, byLeague) = await GetAsync(
            "HOU",
            f => f.EspnPoolEntries.Add(Entry(-16034, "WAIVERS", ClearsAtMs))
        );

        Assert.Equal(
            """{"state":"onWaivers","waiverClearsAt":"2026-12-09T08:00:00+00:00"}""",
            byLeague["E1"]
        );
    }

    [Fact]
    public async Task The_game_started_signal_reads_espns_lock_flags_for_any_nfl_player()
    {
        await using var baseFactory = EspnFactory();
        baseFactory.EspnPoolEntries.Add(Locked(222));
        baseFactory.EspnPoolEntries.Add(Entry(-16034, "FREEAGENT"));
        await using var factory = WithLeagues(baseFactory);

        var started = await factory
            .Services.GetRequiredService<IGameStartedSignal>()
            .HasStartedAsync(["p2", "HOU", "k3"]);

        Assert.Equal(GameStart.Started, started["p2"]);
        Assert.Equal(GameStart.NotStarted, started["HOU"]);
        Assert.Equal(GameStart.Unknown, started["k3"]);
    }

    [Fact]
    public async Task Without_espn_or_a_schedule_the_game_started_signal_is_unknown()
    {
        await using var factory = new ApiTestFactory();

        var started = await factory
            .Services.GetRequiredService<IGameStartedSignal>()
            .HasStartedAsync(["p2"]);

        Assert.Equal(GameStart.Unknown, started["p2"]);
        var lookup = Assert.Single(factory.Services.GetServices<IProviderWaiverStatusLookup>());
        Assert.Equal("sleeper", lookup.Provider);
    }

    private static EspnPoolPlayer Locked(long id)
    {
        var entry = Entry(id, "WAIVERS");
        entry.LineupLocked = true;
        entry.RosterLocked = true;
        return entry;
    }
}
