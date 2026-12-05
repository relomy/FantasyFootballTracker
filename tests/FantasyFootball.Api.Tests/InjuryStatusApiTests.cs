using System.Net.Http.Json;
using System.Text.Json;
using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Players;
using FantasyFootball.Application.Trending;
using FantasyFootball.Infrastructure.Providers.Espn;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace FantasyFootball.Api.Tests;

// Injury status reaches every player list as the normalized code (GLOSSARY.md "Injury status").
// The test catalog has p1 (espn_id 111) as Questionable and p2 (espn_id 222) with no status.
public sealed class InjuryStatusApiTests
{
    private static Dictionary<string, JsonElement> ById(JsonElement players) =>
        players.EnumerateArray().ToDictionary(p => p.GetProperty("playerId").GetString()!, p => p);

    private static string? InjuryOf(JsonElement player) =>
        player.TryGetProperty("injuryStatus", out var status) ? status.GetString() : null;

    [Fact]
    public async Task Sleeper_roster_carries_the_normalized_injury_status()
    {
        await using var factory = new ApiTestFactory();
        factory.SleeperProvider.RosterPlayers.Add(new PlayerDto("p2", "Player Two", "WR", "MIN"));
        factory.SleeperProvider.RosterPlayers.Add(new PlayerDto("p-gone", "Gone", "TE", "FA"));
        var client = factory.CreateClient();

        var roster = await client.GetFromJsonAsync<JsonElement>("/api/leagues/sleeper/123/roster");
        var players = ById(roster.GetProperty("teams")[0].GetProperty("players"));

        Assert.Equal("Q", InjuryOf(players["p1"]));
        Assert.Null(InjuryOf(players["p2"])); // healthy
        Assert.Null(InjuryOf(players["p-gone"])); // missing from the catalog
    }

    [Fact]
    public async Task Roster_still_loads_without_injury_status_when_the_catalog_is_unavailable()
    {
        // Injury status decorates the roster; only the roster fetch decides whether it fails
        // (docs/adr/0004).
        await using var baseFactory = new ApiTestFactory();
        await using var factory = baseFactory.WithWebHostBuilder(b =>
            b.ConfigureTestServices(services =>
            {
                services.RemoveAll<IPlayersCatalog>();
                services.AddSingleton<IPlayersCatalog>(new FailingCatalog());
            })
        );
        var client = factory.CreateClient();

        var res = await client.GetAsync("/api/leagues/sleeper/123/roster");

        res.EnsureSuccessStatusCode();
        var roster = await res.Content.ReadFromJsonAsync<JsonElement>();
        var players = ById(roster.GetProperty("teams")[0].GetProperty("players"));
        Assert.Null(InjuryOf(players["p1"]));
    }

    [Fact]
    public async Task Espn_roster_player_mapped_through_the_crosswalk_carries_injury_status()
    {
        await using var factory = new ApiTestFactory
        {
            EspnRosters =
            [
                new EspnTeamRoster
                {
                    TeamId = "1",
                    TeamName = "Espn Team",
                    Players =
                    [
                        new EspnRosterPlayer { EspnId = "111" },
                        new EspnRosterPlayer { EspnId = "222" },
                    ],
                },
            ],
        };
        var client = factory.CreateClient();

        var roster = await client.GetFromJsonAsync<JsonElement>("/api/leagues/espn/456/roster");
        var players = ById(roster.GetProperty("teams")[0].GetProperty("players"));

        Assert.Equal("Q", InjuryOf(players["p1"]));
        Assert.Null(InjuryOf(players["p2"]));
    }

    [Fact]
    public async Task Search_hits_carry_injury_status()
    {
        await using var factory = new ApiTestFactory();
        var client = factory.CreateClient();

        var hits = await client.GetFromJsonAsync<JsonElement>("/api/players/suggest?q=Player");
        var players = ById(hits);

        Assert.Equal("Q", InjuryOf(players["p1"]));
        Assert.Null(InjuryOf(players["p2"]));
    }

    [Fact]
    public async Task Trending_players_carry_injury_status()
    {
        // The real trending service hydrates from the catalog; only Sleeper's signal is faked.
        await using var baseFactory = new ApiTestFactory();
        await using var factory = baseFactory.WithWebHostBuilder(b =>
            b.ConfigureTestServices(services =>
            {
                services.RemoveAll<ITrendingSignalSource>();
                services.AddSingleton<ITrendingSignalSource>(new FixedSignal());
                services.RemoveAll<ITrendingPlayersService>();
                services.AddSingleton<ITrendingPlayersService>(sp =>
                    sp.GetRequiredService<TrendingPlayersService>()
                );
            })
        );
        var client = factory.CreateClient();

        var trending = await client.GetFromJsonAsync<JsonElement>("/api/trending/players");
        var adds = trending
            .GetProperty("adds")
            .GetProperty("items")
            .EnumerateArray()
            .ToDictionary(
                i => i.GetProperty("player").GetProperty("playerId").GetString()!,
                i => i.GetProperty("player")
            );

        Assert.Equal("Q", InjuryOf(adds["p1"]));
        Assert.Null(InjuryOf(adds["p2"]));
    }

    private sealed class FixedSignal : ITrendingSignalSource
    {
        public Task<IReadOnlyList<TrendingSignalEntry>> GetAsync(
            string activityType,
            int lookbackHours,
            int limit,
            CancellationToken ct = default
        ) =>
            Task.FromResult<IReadOnlyList<TrendingSignalEntry>>([
                new TrendingSignalEntry("p1", 9),
                new TrendingSignalEntry("p2", 3),
            ]);
    }

    private sealed class FailingCatalog : IPlayersCatalog
    {
        private static Exception Down() => new HttpRequestException("catalog unavailable");

        public Task WarmAsync(CancellationToken ct = default) => throw Down();

        public Task<PlayersSnapshot> GetSnapshotAsync(CancellationToken ct = default) =>
            throw Down();

        public Task<PlayerDetail?> GetPlayerAsync(
            string playerId,
            CancellationToken ct = default
        ) => throw Down();

        public Task<PlayersCatalogStatus> GetStatusAsync(CancellationToken ct = default) =>
            throw Down();

        public Task<IReadOnlyList<PlayerLite>> SearchByNameAsync(
            string query,
            int limit = 10,
            CancellationToken ct = default
        ) => throw Down();
    }
}
