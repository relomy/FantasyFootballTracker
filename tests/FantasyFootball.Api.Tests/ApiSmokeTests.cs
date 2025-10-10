using System.Linq;
using System.Net;
using System.Net.Http.Json;
using FantasyFootball.Application.Abstractions;
using FantasyFootball.Application.Dtos;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FantasyFootball.Api.Tests;

public class ApiSmokeTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public ApiSmokeTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureServices(services =>
            {
                // Remove the real registration (SleeperProvider)
                var existing = services.FirstOrDefault(d =>
                    d.ServiceType == typeof(IFantasyProvider)
                );
                if (existing is not null)
                {
                    services.Remove(existing);
                }

                // Add our deterministic fake
                services.AddSingleton<IFantasyProvider, FakeProvider>();
            });
        });
    }

    [Fact]
    public async Task Health_Returns_Ok()
    {
        var client = _factory.CreateClient();
        var res = await client.GetAsync("/api/health");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
    }

    [Fact]
    public async Task GetLeague_Returns_Ok_WithData()
    {
        var client = _factory.CreateClient();
        var res = await client.GetAsync("/api/leagues/sleeper/demo-league");

        res.EnsureSuccessStatusCode();

        // Use a local shape to deserialize just what we assert
        var payload = await res.Content.ReadFromJsonAsync<LeaguePayload>();
        Assert.NotNull(payload);
        Assert.Equal("demo-league", payload!.leagueId);
        Assert.Equal("sleeper", payload.platform);
        Assert.Equal("nfl", payload.sport);
    }

    private sealed record LeaguePayload(
        string leagueId,
        string name,
        int season,
        string platform,
        string sport
    );

    // Deterministic, in-memory fake
    private sealed class FakeProvider : IFantasyProvider
    {
        public Task<LeagueDto?> GetLeagueAsync(string leagueId, CancellationToken ct = default) =>
            Task.FromResult<LeagueDto?>(
                new LeagueDto(leagueId, "Test League", 2025, "sleeper", "nfl")
            );

        public Task<RosterDto> GetRostersAsync(string leagueId, CancellationToken ct = default) =>
            Task.FromResult(
                new RosterDto(
                    leagueId,
                    new[]
                    {
                        new TeamWithPlayersDto(
                            new TeamDto("r1", "Team 1", "Alice"),
                            new[] { new PlayerDto("p1", "Player One", "RB", "SF") }
                        ),
                    }
                )
            );

        public Task<IReadOnlyList<WaiverEntryDto>> GetWaiversAsync(
            string leagueId,
            CancellationToken ct = default
        ) => Task.FromResult<IReadOnlyList<WaiverEntryDto>>(Array.Empty<WaiverEntryDto>());
    }
}
