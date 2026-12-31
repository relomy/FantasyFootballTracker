using System.Net;
using System.Net.Http.Json;
using FantasyFootball.Application.Dtos;

namespace FantasyFootball.Api.Tests;

public class ApiSmokeTests : IClassFixture<ApiTestFactory>
{
    private readonly ApiTestFactory _factory;

    public ApiSmokeTests(ApiTestFactory factory) => _factory = factory;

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
        Assert.Equal("demo-league", payload.leagueId);
        Assert.Equal("sleeper", payload.platform);
        Assert.Equal("nfl", payload.sport);
    }

    [Fact]
    public async Task Waivers_route_is_not_served()
    {
        var client = _factory.CreateClient();
        var res = await client.GetAsync("/api/leagues/sleeper/demo-league/waivers");

        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
    }

    private sealed record LeaguePayload(
        string leagueId,
        string name,
        int season,
        string platform,
        string sport
    );
}
