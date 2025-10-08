using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace FantasyFootball.Api.Tests;

public class ApiSmokeTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public ApiSmokeTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory.WithWebHostBuilder(_ => { /* customize if needed */ });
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
        var payload = await res.Content.ReadFromJsonAsync<LeagueDto>();

        Assert.NotNull(payload);
        Assert.Equal("demo-league", payload!.LeagueId);
        Assert.Equal("sleeper", payload.Platform);
    }

    // Minimal DTO to deserialize just what we assert against
    private sealed record LeagueDto(string LeagueId, string Name, int Season, string Platform, string Sport);
}