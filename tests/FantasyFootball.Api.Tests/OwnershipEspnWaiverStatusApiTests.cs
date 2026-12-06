using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FantasyFootball.Infrastructure.Providers.Espn;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;

namespace FantasyFootball.Api.Tests;

// ESPN leagues take each absent player's League availability from ESPN's own waiver status,
// through the real ESPN lookup and the catalog crosswalk (p1 → 111, p2 → 222, k3 has none).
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

    private static async Task<(
        HttpStatusCode Status,
        Dictionary<string, string> ByLeague
    )> GetAsync(string playerId, Action<ApiTestFactory> arrange)
    {
        await using var baseFactory = new ApiTestFactory
        {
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
        arrange(baseFactory);
        await using var factory = baseFactory.WithWebHostBuilder(b =>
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

    private static EspnPoolPlayer Entry(long id, string status, long? processDate = null) =>
        new()
        {
            Id = id,
            Status = status,
            WaiverProcessDate = processDate,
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
    public async Task Espn_saying_on_team_for_a_player_absent_from_our_roster_is_unknown()
    {
        var (_, byLeague) = await GetAsync("p2", f => f.EspnPoolEntries.Add(Entry(222, "ONTEAM")));

        Assert.Equal("""{"state":"unknown","reason":"waiverStatusUnavailable"}""", byLeague["E1"]);
    }

    [Fact]
    public async Task A_player_without_an_espn_id_is_unknown_in_espn_leagues()
    {
        var (_, byLeague) = await GetAsync("k3", _ => { });

        Assert.Equal("""{"state":"unknown","reason":"waiverStatusUnavailable"}""", byLeague["E1"]);
        Assert.Equal("""{"state":"freeAgent"}""", byLeague["S1"]);
    }

    [Fact]
    public async Task An_espn_player_pool_outage_is_unknown_and_the_endpoint_still_answers()
    {
        var (status, byLeague) = await GetAsync(
            "p2",
            f => f.EspnPoolFailure = new HttpRequestException("401 Unauthorized")
        );

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("""{"state":"unknown","reason":"waiverStatusUnavailable"}""", byLeague["E1"]);
    }
}
