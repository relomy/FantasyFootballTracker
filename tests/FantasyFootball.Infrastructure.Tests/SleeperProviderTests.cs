using System.Collections.Generic;
using System.Net.Http;
using System.Threading.Tasks;
using FantasyFootball.Application.Players;
using FantasyFootball.Infrastructure.Providers.Sleeper;
using FantasyFootball.Infrastructure.Tests.Http;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace FantasyFootball.Infrastructure.Tests;

file sealed class FakePlayersCatalog(Dictionary<string, PlayerLite> seed) : IPlayersCatalog
{
    private readonly PlayersSnapshot _snapshot = new(seed);

    public Task<PlayersSnapshot> GetSnapshotAsync(CancellationToken ct = default) =>
        Task.FromResult(_snapshot);

    public Task WarmAsync(CancellationToken ct = default) => Task.CompletedTask;

    public Task<PlayersCatalogStatus> GetStatusAsync(CancellationToken ct = default) =>
        Task.FromResult(
            new PlayersCatalogStatus(Etag: null, LastUpdatedUtc: null, Count: _snapshot.Count)
        );
}

public class SleeperProviderTests
{
    private static (SleeperProvider sut, StubHttpMessageHandler stub) BuildProviderWithStub(
        Dictionary<string, string> routes
    )
    {
        var handler = new StubHttpMessageHandler();
        foreach (var kvp in routes)
            handler.AddJson(kvp.Key, kvp.Value);

        // Players catalog default: minimal set so we can enrich names/positions
        if (!routes.ContainsKey("v1/players/nfl"))
        {
            handler.AddJson(
                "v1/players/nfl", /* players */
                """
                {
                  "p-101": { "full_name":"Christian McCaffrey", "position":"RB", "team":"SF" },
                  "p-102": { "full_name":"Justin Jefferson",   "position":"WR", "team":"MIN" },
                  "p-201": { "full_name":"Bijan Robinson",     "position":"RB", "team":"ATL" },
                  "w-303": { "full_name":"Sam LaPorta",        "position":"TE", "team":"DET" }
                }
                """,
                etag: "\"etag-1\""
            );
        }

        // State default (for waivers)
        if (!routes.ContainsKey("v1/state/nfl"))
        {
            handler.AddJson("v1/state/nfl", """{ "season_type":"regular", "week": 5 }""");
        }

        var http = new HttpClient(handler)
        {
            BaseAddress = new System.Uri("https://api.sleeper.app/"),
        };
        var api = new SleeperApiClient(http, NullLogger<SleeperApiClient>.Instance);
        var catalog = new FakePlayersCatalog(
            new Dictionary<string, PlayerLite>
            {
                ["p-101"] = new PlayerLite("Christian McCaffrey", "RB", "SF"),
                ["p-102"] = new PlayerLite("Justin Jefferson", "WR", "MIN"),
                ["p-201"] = new PlayerLite("Bijan Robinson", "RB", "ATL"),
                ["w-303"] = new PlayerLite("Sam LaPorta", "TE", "DET"),
            }
        );

        var sut = new SleeperProvider(api, catalog, NullLogger<SleeperProvider>.Instance);
        return (sut, handler);
    }

    [Fact]
    public async Task GetLeagueAsync_Maps_Basic_Fields()
    {
        var (sut, _) = BuildProviderWithStub(
            new Dictionary<string, string>
            {
                ["v1/league/demo-league"] = """
                { "league_id":"demo-league", "name":"Demo League", "season":2025, "sport":"nfl" }
                """,
            }
        );

        var dto = await sut.GetLeagueAsync("demo-league");

        Assert.NotNull(dto);
        Assert.Equal("demo-league", dto!.LeagueId);
        Assert.Equal("Demo League", dto.Name);
        Assert.Equal(2025, dto.Season);
        Assert.Equal("sleeper", dto.Platform);
        Assert.Equal("nfl", dto.Sport);
    }

    [Fact]
    public async Task GetRostersAsync_Enriches_Player_Metadata_From_Cache()
    {
        var (sut, _) = BuildProviderWithStub(
            new Dictionary<string, string>
            {
                ["v1/league/demo-league/users"] = """
                [
                  { "user_id":"u1", "display_name":"Alice" },
                  { "user_id":"u2", "display_name":"Bob" }
                ]
                """,
                ["v1/league/demo-league/rosters"] = """
                [
                  { "roster_id":1, "owner_id":"u1", "players": ["p-101","p-102"] },
                  { "roster_id":2, "owner_id":"u2", "players": ["p-201"] }
                ]
                """,
            }
        );

        var roster = await sut.GetRostersAsync("demo-league");

        Assert.Equal("demo-league", roster.LeagueId);
        Assert.Equal(2, roster.Teams.Count);

        var t1 = roster.Teams[0];
        Assert.Equal("Alice", t1.Team.Owner);
        Assert.Collection(
            t1.Players,
            p => Assert.Equal("Christian McCaffrey", p.FullName),
            p => Assert.Equal("Justin Jefferson", p.FullName)
        );
    }

    [Fact]
    public async Task GetWaiversAsync_Maps_Waiver_Transactions()
    {
        var (sut, _) = BuildProviderWithStub(
            new Dictionary<string, string>
            {
                ["v1/league/demo-league/rosters"] = """
                [
                  { "roster_id":1, "owner_id":"u1", "players": ["p-101"] },
                  { "roster_id":2, "owner_id":"u2", "players": ["p-201"] }
                ]
                """,
                ["v1/league/demo-league/transactions/5"] = """
                [
                  { "transaction_id":"t1", "type":"waiver", "status":"complete", "roster_id":2, "waiver_bid":17,
                    "adds": { "w-303":"1" } }
                ]
                """,
            }
        );

        var waivers = await sut.GetWaiversAsync("demo-league");

        Assert.Single(waivers);
        var w = waivers[0];

        Assert.Equal("claimed", w.Status);
        Assert.Equal("r1", w.AddedByTeamId); // roster_id 1 -> team "r1"
        Assert.Equal(17m, w.BidAmount);
        Assert.Equal("Sam LaPorta", w.Player.FullName);
    }
}
