using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FantasyFootball.Api.Tests.TestLogging;
using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Players;
using FantasyFootball.Application.Trending;
using FantasyFootball.Infrastructure.Providers.Espn;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace FantasyFootball.Api.Tests;

// Injury status reaches every player list as the normalized code (GLOSSARY.md "Injury status").
// The test catalog has p1 (espn_id 111) as Questionable and p2 (espn_id 222) with no status.
public sealed class InjuryStatusApiTests
{
    private static Dictionary<string, JsonElement> ById(JsonElement players) =>
        players.EnumerateArray().ToDictionary(p => p.GetProperty("playerId").GetString()!, p => p);

    private static string? InjuryOf(JsonElement player) =>
        player.TryGetProperty("injuryStatus", out var status) ? status.GetString() : null;

    // The wire form of the roster's Checked injury status: state, then the code or the reason.
    private static (string State, string? Detail) RosterInjuryOf(JsonElement player)
    {
        var status = player.GetProperty("injuryStatus");
        return status.GetProperty("state").GetString() == "known"
            ? ("known", status.GetProperty("value").GetString())
            : ("unknown", status.GetProperty("reason").GetString());
    }

    [Fact]
    public async Task Sleeper_roster_carries_the_normalized_injury_status()
    {
        await using var factory = new ApiTestFactory();
        factory.SleeperProvider.RosterPlayers.Add(new PlayerDto("p2", "Player Two", "WR", "MIN"));
        factory.SleeperProvider.RosterPlayers.Add(new PlayerDto("p-gone", "Gone", "TE", "FA"));
        var client = factory.CreateClient();

        var roster = await client.GetFromJsonAsync<JsonElement>("/api/leagues/sleeper/123/roster");
        var players = ById(roster.GetProperty("teams")[0].GetProperty("players"));

        Assert.Equal(("known", "Q"), RosterInjuryOf(players["p1"]));
        Assert.Equal(("known", null), RosterInjuryOf(players["p2"])); // healthy
        Assert.Equal(("known", null), RosterInjuryOf(players["p-gone"])); // missing from the catalog
    }

    [Fact]
    public async Task Roster_answers_200_with_every_injury_unknown_and_a_warning_when_the_catalog_cannot_be_read()
    {
        // Injury status decorates the roster; only the roster fetch decides whether it fails
        // (docs/adr/0004).
        using var logs = new InMemoryLoggerProvider();
        await using var baseFactory = new ApiTestFactory
        {
            EspnSchedule = new EspnScheduleStub
            {
                Json =
                    """{ "settings": { "proTeams": [{ "id": 1, "abbrev": "SF", "byeWeek": 9, "proGamesByScoringPeriod": {} }] } }""",
            },
        };
        baseFactory.SleeperApi.State =
            """{ "season_type":"regular", "week":9, "leg":9, "season":"2026", "league_season":"2026" }""";
        await using var factory = baseFactory.WithWebHostBuilder(b =>
        {
            b.ConfigureLogging(logging => logging.AddProvider(logs));
            b.ConfigureTestServices(services =>
            {
                services.RemoveAll<IPlayersCatalog>();
                services.AddSingleton<IPlayersCatalog>(new FailingCatalog());
            });
        });
        baseFactory.SleeperProvider.RosterPlayers.Add(
            new PlayerDto("p2", "Player Two", "WR", "MIN")
        );
        var client = factory.CreateClient();

        var res = await client.GetAsync("/api/leagues/sleeper/123/roster");

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var roster = await res.Content.ReadFromJsonAsync<JsonElement>();
        var players = ById(roster.GetProperty("teams")[0].GetProperty("players"));
        Assert.Equal(("unknown", "readFailed"), RosterInjuryOf(players["p1"]));
        Assert.Equal(("unknown", "readFailed"), RosterInjuryOf(players["p2"]));
        var bye = players["p1"].GetProperty("byeThisWeek");
        Assert.Equal("known", bye.GetProperty("state").GetString()); // SF is on its bye
        Assert.True(bye.GetProperty("value").GetBoolean());
        Assert.Contains(
            logs.Entries,
            e => e.Level == LogLevel.Warning && e.Message.Contains("Injury catalog unavailable")
        );
    }

    [Fact]
    public async Task Roster_does_not_report_a_cancelled_catalog_read_as_unknown()
    {
        await using var baseFactory = new ApiTestFactory();
        await using var factory = baseFactory.WithWebHostBuilder(b =>
            b.ConfigureTestServices(services =>
            {
                services.RemoveAll<IPlayersCatalog>();
                services.AddSingleton<IPlayersCatalog>(
                    new FailingCatalog(new OperationCanceledException())
                );
            })
        );
        var client = factory.CreateClient();

        var res = await client.GetAsync("/api/leagues/sleeper/123/roster");

        Assert.NotEqual(HttpStatusCode.OK, res.StatusCode);
    }

    [Fact]
    public async Task Player_detail_fails_when_the_catalog_cannot_be_read()
    {
        await using var baseFactory = new ApiTestFactory();
        await using var factory = baseFactory.WithWebHostBuilder(b =>
            b.ConfigureTestServices(services =>
            {
                services.RemoveAll<IPlayersCatalog>();
                services.AddSingleton<IPlayersCatalog>(new FailingCatalog());
            })
        );
        var client = factory.CreateClient();

        var res = await client.GetAsync("/api/players/p1");

        Assert.False(res.IsSuccessStatusCode);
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

        Assert.Equal(("known", "Q"), RosterInjuryOf(players["p1"]));
        Assert.Equal(("known", null), RosterInjuryOf(players["p2"]));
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

    private sealed class FailingCatalog(Exception? error = null) : IPlayersCatalog
    {
        private Exception Down() => error ?? new HttpRequestException("catalog unavailable");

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
