using System.Collections.Generic;
using System.Net.Http;
using System.Threading.Tasks;
using FantasyFootball.Application.Errors;
using FantasyFootball.Application.Players;
using FantasyFootball.Infrastructure.Providers.Sleeper;
using FantasyFootball.Infrastructure.Tests.Http;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace FantasyFootball.Infrastructure.Tests;

file sealed class FakePlayersCatalog(Dictionary<string, PlayerLite> seed) : IPlayersCatalog
{
    private readonly PlayersSnapshot _snapshot = new(
        seed.ToDictionary(
            kv => kv.Key,
            kv => new PlayerDetail(
                kv.Value.PlayerId,
                kv.Value.FullName,
                kv.Value.Position,
                kv.Value.NflTeam,
                kv.Value.SearchRank
            )
        )
    );

    public Task<PlayersSnapshot> GetSnapshotAsync(CancellationToken ct = default) =>
        Task.FromResult(_snapshot);

    public Task<PlayerDetail?> GetPlayerAsync(string playerId, CancellationToken ct = default) =>
        Task.FromResult(_snapshot.TryGetDetail(playerId, out var d) ? d : null);

    public Task WarmAsync(CancellationToken ct = default) => Task.CompletedTask;

    public Task<PlayersCatalogStatus> GetStatusAsync(CancellationToken ct = default) =>
        Task.FromResult(
            new PlayersCatalogStatus(Etag: null, LastUpdatedUtc: null, Count: _snapshot.Count)
        );

    public Task<IReadOnlyList<PlayerLite>> SearchByNameAsync(
        string query,
        int limit = 10,
        CancellationToken ct = default
    )
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return Task.FromResult<IReadOnlyList<PlayerLite>>(Array.Empty<PlayerLite>());
        }

        // Clamp limit for predictable results
        var max = Math.Clamp(limit, 1, 50);

        // Filter snapshot results
        var results = _snapshot
            .All.Where(p => p.FullName.Contains(query, StringComparison.OrdinalIgnoreCase))
            .OrderBy(p => p.FullName)
            .ThenBy(p => p.PlayerId)
            .Take(max)
            .ToList();

        return Task.FromResult<IReadOnlyList<PlayerLite>>(results);
    }
}

public class SleeperProviderTests
{
    private static (
        SleeperProvider sut,
        StubHttpMessageHandler stub,
        HttpClient http
    ) BuildProviderWithStub(Dictionary<string, string> routes)
    {
        var handler = new StubHttpMessageHandler();
        foreach (var kvp in routes)
        {
            handler.AddJson(kvp.Key, kvp.Value);
        }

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
                ["p-101"] = new PlayerLite("1", "Christian McCaffrey", "RB", "SF"),
                ["p-102"] = new PlayerLite("2", "Justin Jefferson", "WR", "MIN"),
                ["p-201"] = new PlayerLite("3", "Bijan Robinson", "RB", "ATL"),
                ["w-303"] = new PlayerLite("4", "Sam LaPorta", "TE", "DET"),
            }
        );

        var sut = new SleeperProvider(api, catalog, NullLogger<SleeperProvider>.Instance);
        return (sut, handler, http);
    }

    [Fact]
    public async Task GetLeagueAsync_Maps_Basic_Fields()
    {
        var (sut, _, http) = BuildProviderWithStub(
            new Dictionary<string, string>
            {
                ["v1/league/demo-league"] = """
                { "league_id":"demo-league", "name":"Demo League", "season":2025, "sport":"nfl" }
                """,
            }
        );
        using var ownedHttp = http;

        var dto = await sut.GetLeagueAsync("demo-league");

        Assert.NotNull(dto);
        Assert.Equal("demo-league", dto!.LeagueId);
        Assert.Equal("Demo League", dto.Name);
        Assert.Equal(2025, dto.Season);
        Assert.Equal("sleeper", dto.Platform);
        Assert.Equal("nfl", dto.Sport);
    }

    [Fact]
    public async Task GetRostersAsync_Throws_ProviderUnavailable_When_Rosters_Payload_Is_Null()
    {
        // A missing rosters payload must not read as a loaded-but-empty league (docs/adr/0004).
        var (sut, _, http) = BuildProviderWithStub(
            new Dictionary<string, string>
            {
                ["v1/league/demo-league/users"] = """[ { "user_id":"u1" } ]""",
                ["v1/league/demo-league/rosters"] = "null",
            }
        );
        using var ownedHttp = http;

        var ex = await Assert.ThrowsAsync<ProviderUnavailableException>(() =>
            sut.GetRostersAsync("demo-league")
        );
        Assert.Contains("demo-league", ex.Message);
    }

    [Fact]
    public async Task GetRostersAsync_Returns_Empty_Teams_For_A_League_With_No_Rosters()
    {
        // A league that loaded with no rosters is a genuine empty league, not a failure.
        var (sut, _, http) = BuildProviderWithStub(
            new Dictionary<string, string>
            {
                ["v1/league/demo-league/users"] = "[]",
                ["v1/league/demo-league/rosters"] = "[]",
            }
        );
        using var ownedHttp = http;

        var roster = await sut.GetRostersAsync("demo-league");

        Assert.Empty(roster.Teams);
    }

    [Fact]
    public async Task GetRostersAsync_Enriches_Player_Metadata_From_Cache()
    {
        var (sut, _, http) = BuildProviderWithStub(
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
        using var ownedHttp = http;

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
    public async Task GetRostersAsync_Surfaces_Owner_Identity_Tokens_Including_CoOwners_And_Usernames()
    {
        var (sut, _, http) = BuildProviderWithStub(
            new Dictionary<string, string>
            {
                ["v1/league/demo-league/users"] = """
                [
                  { "user_id":"u1", "display_name":"Alice", "username":"alice_h" },
                  { "user_id":"u2", "display_name":"Bob",   "username":"bob_h" }
                ]
                """,
                ["v1/league/demo-league/rosters"] = """
                [
                  { "roster_id":1, "owner_id":"u1", "co_owners":["u2"], "players": ["p-101"] }
                ]
                """,
            }
        );
        using var ownedHttp = http;

        var roster = await sut.GetRostersAsync("demo-league");
        var team = Assert.Single(roster.Teams);

        // Owner and co-owner each contribute BOTH their user_id and their username as tokens.
        Assert.Contains("u1", team.Team.OwnerIdentityTokens);
        Assert.Contains("alice_h", team.Team.OwnerIdentityTokens);
        Assert.Contains("u2", team.Team.OwnerIdentityTokens);
        Assert.Contains("bob_h", team.Team.OwnerIdentityTokens);
    }

    [Fact]
    public async Task GetWaiversAsync_Maps_Waiver_Transactions()
    {
        var (sut, _, http) = BuildProviderWithStub(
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
                  { "transaction_id":"t1", "type":"waiver", "status":"complete", "roster_id":2,
                    "settings": { "waiver_bid":17 },
                    "adds": { "w-303":"1" } }
                ]
                """,
                ["v1/league/demo-league/users"] = """
                [
                  { "user_id": "u1", "display_name": "Alice" },
                  { "user_id": "u2", "display_name": "Bob" }
                ]
                """,
            }
        );
        using var ownedHttp = http;

        // Act
        var waivers = await sut.GetWaiversAsync("demo-league");

        // Assert
        var w = Assert.Single(waivers);

        // Status mapping
        Assert.Equal("claimed", w.Status);

        // Team mapping:
        //  - the add maps to roster_id "1" (string) in 'adds'
        //  - we map roster_id 1 -> teamId "r1"
        Assert.Equal("r1", w.AddedByTeamId);

        // Owner mapping for the team that received the player (roster_id 1 -> owner u1)
        Assert.Equal("u1", w.AddedByOwnerId); // new field we added
        Assert.Equal("Alice", w.AddedByOwnerName); // owner display name
        Assert.Equal("Team Alice", w.AddedByTeamName); // synthesized team name (no metadata.team_name)

        // Bid amount (nested shape supported)
        Assert.Equal(17m, w.BidAmount);

        // Player projection (from catalog snapshot mapping)
        Assert.Equal("Sam LaPorta", w.PlayerAdded?.FullName);
    }

    [Fact]
    public async Task GetWaiversAsync_WithWeekFilter_FetchesOnlyThatWeek()
    {
        var (sut, _, http) = BuildProviderWithStub(
            new Dictionary<string, string>
            {
                ["v1/league/demo-league/rosters"] = """
                [
                  { "roster_id":1, "owner_id":"u1", "players": ["p-101"] }
                ]
                """,
                ["v1/league/demo-league/users"] = """
                [ { "user_id": "u1", "display_name": "Alice" } ]
                """,
                // week 3: the requested filter
                ["v1/league/demo-league/transactions/3"] = """
                [
                  { "transaction_id":"t3", "type":"waiver", "status":"complete", "roster_id":1,
                    "adds": { "w-303":"1" } }
                ]
                """,
                // week 5 (current, per the default "v1/state/nfl" stub): must NOT be fetched
                ["v1/league/demo-league/transactions/5"] = """
                [
                  { "transaction_id":"t5", "type":"waiver", "status":"complete", "roster_id":1,
                    "adds": { "p-101":"1" } }
                ]
                """,
            }
        );
        using var ownedHttp = http;

        var waivers = await sut.GetWaiversAsync("demo-league", week: 3);

        var w = Assert.Single(waivers);
        Assert.Equal("Sam LaPorta", w.PlayerAdded?.FullName);
    }

    [Fact]
    public async Task GetWaiversAsync_WithWeekZero_FetchesPreseasonActivity()
    {
        var (sut, _, http) = BuildProviderWithStub(
            new Dictionary<string, string>
            {
                ["v1/league/demo-league/rosters"] = """
                [
                  { "roster_id":1, "owner_id":"u1", "players": ["p-101"] }
                ]
                """,
                ["v1/league/demo-league/users"] = """
                [ { "user_id": "u1", "display_name": "Alice" } ]
                """,
                ["v1/league/demo-league/transactions/0"] = """
                [
                  { "transaction_id":"t0", "type":"waiver", "status":"complete", "roster_id":1,
                    "adds": { "w-303":"1" } }
                ]
                """,
            }
        );
        using var ownedHttp = http;

        var waivers = await sut.GetWaiversAsync("demo-league", week: 0);

        var w = Assert.Single(waivers);
        Assert.Equal("Sam LaPorta", w.PlayerAdded?.FullName);
    }

    [Fact]
    public async Task GetRostersAsync_Rolls_Stale_Prior_Season_League_Forward_To_Current_Season()
    {
        // Regression: configured id is last season's (frozen) league; the player is only on a
        // roster in the current-season successor, which Sleeper exposes via a member's leagues.
        var (sut, _, http) = BuildProviderWithStub(
            new Dictionary<string, string>
            {
                ["v1/state/nfl"] = """
                { "season_type":"regular", "week": 9, "league_season":"2026" }
                """,
                ["v1/league/old-25"] = """
                { "league_id":"old-25", "name":"L", "season":2025, "sport":"nfl" }
                """,
                ["v1/league/old-25/users"] = """[ { "user_id":"u1", "display_name":"Alice" } ]""",
                ["v1/league/old-25/rosters"] =
                    """[ { "roster_id":1, "owner_id":"u1", "players": [] } ]""",
                ["v1/user/u1/leagues/nfl/2026"] = """
                [ { "league_id":"new-26", "name":"L", "season":2026, "sport":"nfl", "previous_league_id":"old-25" } ]
                """,
                ["v1/league/new-26"] = """
                { "league_id":"new-26", "name":"L", "season":2026, "sport":"nfl", "previous_league_id":"old-25" }
                """,
                ["v1/league/new-26/users"] = """[ { "user_id":"u1", "display_name":"Alice" } ]""",
                ["v1/league/new-26/rosters"] = """
                [ { "roster_id":1, "owner_id":"u1", "players": ["p-101"] } ]
                """,
            }
        );
        using var ownedHttp = http;

        var roster = await sut.GetRostersAsync("old-25");
        var league = await sut.GetLeagueAsync("old-25");

        Assert.Equal("old-25", roster.LeagueId); // configured id is preserved for callers
        Assert.Equal(
            "Christian McCaffrey",
            Assert.Single(Assert.Single(roster.Teams).Players).FullName
        );
        Assert.Equal(2026, league!.Season);
    }
}
