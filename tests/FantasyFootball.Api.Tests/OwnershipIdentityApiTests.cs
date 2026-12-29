using System.Net.Http.Json;
using FantasyFootball.Application.Abstractions;
using FantasyFootball.Application.Configuration;
using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Ownership;
using FantasyFootball.Application.Players;
using FantasyFootball.Application.Services;
using FantasyFootball.Infrastructure.Configuration;
using FantasyFootball.Infrastructure.Identity;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace FantasyFootball.Api.Tests;

// End-to-end through the real pipeline (config → PlayerOwnershipService → MyTeamIdentity → JSON):
// the owned-by-me flag appears when a MyTeams identity is configured, and unconfigured leagues stay
// neutral. Mirrors the existing OwnershipApiTests prior art (a minimal self-hosted app) so the league
// set is deterministic rather than inherited from appsettings.
public class OwnershipIdentityApiTests
{
    // The single configured league (L1) has one team owning player "p1", carrying tokens {1000000000000000001, u-alice}.
    private static async Task<HttpClient> CreateAppAsync(string? sleeperIdentity)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();

        var cfg = new Dictionary<string, string?> { ["Leagues:sleeper:0"] = "L1" };
        if (sleeperIdentity is not null)
        {
            cfg["MyTeams:sleeper"] = sleeperIdentity;
        }
        builder.Configuration.AddInMemoryCollection(cfg);

        // Real options + identity seam, exactly as Program.cs wires them.
        builder.Services.Configure<LeaguesOptions>(builder.Configuration.GetSection("Leagues"));
        builder.Services.Configure<MyTeamsOptions>(builder.Configuration.GetSection("MyTeams"));
        builder.Services.Configure<EspnOptions>(builder.Configuration.GetSection("Espn"));
        // A numeric identity needs no lookup, so the Sleeper client is never called here.
        builder.Services.AddHttpClient("Sleeper");
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<IMyTeamIdentity, MyTeamIdentity>();
        builder.Services.AddSingleton<OwnedByMeMatcher>();

        // Fakes for the provider/catalog seams so the league set stays deterministic.
        builder.Services.AddSingleton<IProviderResolver>(new FakeResolver());
        builder.Services.AddSingleton<IPlayersCatalog>(new FakeCatalog());
        builder.Services.AddTransient<ILeagueRosterSnapshots, LeagueRosterSnapshots>();
        builder.Services.AddSingleton<IWaiverStatusLookup, FreeAgentWaiverStatusLookup>();
        builder.Services.AddTransient<IPlayerOwnershipService, PlayerOwnershipService>();

        var app = builder.Build();
        app.MapGet(
            "/api/players/{playerId}/ownership",
            async (string playerId, IPlayerOwnershipService svc) =>
                Results.Ok(await svc.GetOwnershipAsync(playerId))
        );

        await app.StartAsync();
        return app.GetTestClient();
    }

    [Fact]
    public async Task Ownership_marks_owned_by_me_when_sleeper_identity_configured()
    {
        var client = await CreateAppAsync(sleeperIdentity: "1000000000000000001");

        var dto = await client.GetFromJsonAsync<PlayerOwnershipDto>("/api/players/p1/ownership");

        Assert.NotNull(dto);
        var entry = Assert.Single(dto.Ownerships);
        Assert.Equal("L1", entry.LeagueId);
        Assert.True(entry.OwnedByMe);
        Assert.Contains("1000000000000000001", entry.OwnerIdentityTokens);
    }

    [Fact]
    public async Task Ownership_stays_neutral_when_no_identity_configured()
    {
        var client = await CreateAppAsync(sleeperIdentity: null);

        var dto = await client.GetFromJsonAsync<PlayerOwnershipDto>("/api/players/p1/ownership");

        Assert.NotNull(dto);
        var entry = Assert.Single(dto.Ownerships);
        Assert.Equal("L1", entry.LeagueId);
        Assert.False(entry.OwnedByMe); // unconfigured → neutral, exactly as before the feature
        // Tokens remain on the wire regardless; only the flag changes between the two cases.
        Assert.Contains("1000000000000000001", entry.OwnerIdentityTokens);
    }

    // ----- fakes -----

    private sealed class FakeResolver : IProviderResolver
    {
        private readonly FakeSleeperProvider _sleeper = new();

        public IFantasyProvider Resolve(string provider) =>
            string.Equals(provider.Trim(), "sleeper", StringComparison.OrdinalIgnoreCase)
                ? _sleeper
                : throw new ArgumentException($"Unknown provider '{provider}'.", nameof(provider));
    }

    private sealed class FakeSleeperProvider : IFantasyProvider
    {
        public Task<LeagueDto?> GetLeagueAsync(string leagueId, CancellationToken ct = default) =>
            Task.FromResult<LeagueDto?>(
                new LeagueDto(leagueId, "Test League", 2025, "sleeper", "nfl")
            );

        public Task<Application.Players.DefenseRanks> GetDefenseRanksAsync(
            string leagueId,
            CancellationToken ct = default
        ) => throw new NotSupportedException();

        public Task<IReadOnlySet<string>?> GetLineupPositionsAsync(
            string leagueId,
            CancellationToken ct = default
        ) => Task.FromResult<IReadOnlySet<string>?>(null);

        public Task<RosterDto> GetRostersAsync(string leagueId, CancellationToken ct = default) =>
            Task.FromResult(
                new RosterDto(
                    leagueId,
                    new[]
                    {
                        new TeamWithPlayersDto(
                            new TeamDto("r1", "Team 1", "Alice")
                            {
                                OwnerIdentityTokens = new[] { "1000000000000000001", "u-alice" },
                            },
                            new[] { new PlayerDto("p1", "Player One", "RB", "SF") }
                        ),
                    }
                )
            );

        public Task<IReadOnlyList<WaiverEntryDto>> GetWaiversAsync(
            string leagueId,
            int? week = null,
            CancellationToken ct = default
        ) => Task.FromResult<IReadOnlyList<WaiverEntryDto>>(Array.Empty<WaiverEntryDto>());

        public Task<IReadOnlyList<ActivityEntryDto>> GetActivityAsync(
            string leagueId,
            int weeks = 2,
            CancellationToken ct = default
        ) => Task.FromResult<IReadOnlyList<ActivityEntryDto>>(Array.Empty<ActivityEntryDto>());

        public Task<PlayoffsDto> GetPlayoffsAsync(
            string leagueId,
            CancellationToken ct = default
        ) => Task.FromResult(new PlayoffsDto(null));

        public Task<MatchupDto> GetMatchupAsync(
            string leagueId,
            string teamId,
            CancellationToken ct = default
        ) => Task.FromResult(MatchupDto.None());
    }

    private sealed class FakeCatalog : IPlayersCatalog
    {
        private readonly PlayersSnapshot _snapshot = new(
            new Dictionary<string, PlayerDetail> { ["p1"] = new("p1", "Player One", "RB", "SF") }
        );

        public Task<PlayersSnapshot> GetSnapshotAsync(CancellationToken ct = default) =>
            Task.FromResult(_snapshot);

        public Task<PlayerDetail?> GetPlayerAsync(
            string playerId,
            CancellationToken ct = default
        ) => Task.FromResult(_snapshot.TryGetDetail(playerId, out var d) ? d : null);

        public Task WarmAsync(CancellationToken ct = default) => Task.CompletedTask;

        public Task<PlayersCatalogStatus> GetStatusAsync(CancellationToken ct = default) =>
            Task.FromResult(new PlayersCatalogStatus(null, null, _snapshot.Count));

        public Task<IReadOnlyList<PlayerLite>> SearchByNameAsync(
            string query,
            int limit = 10,
            CancellationToken ct = default
        ) => Task.FromResult<IReadOnlyList<PlayerLite>>(Array.Empty<PlayerLite>());
    }
}
