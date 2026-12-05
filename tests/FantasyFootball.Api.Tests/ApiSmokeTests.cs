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
    public async Task GetWaivers_NonIntegerWeek_Returns400()
    {
        var client = _factory.CreateClient();
        var res = await client.GetAsync("/api/leagues/sleeper/demo-league/waivers?week=abc");

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task GetWaivers_NegativeWeek_Returns400()
    {
        var client = _factory.CreateClient();
        var res = await client.GetAsync("/api/leagues/sleeper/demo-league/waivers?week=-1");

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task GetWaivers_ValidWeek_NoMatchingData_Returns200EmptyArray()
    {
        var client = _factory.CreateClient();
        var res = await client.GetAsync("/api/leagues/sleeper/demo-league/waivers?week=999");

        res.EnsureSuccessStatusCode();
        var payload = await res.Content.ReadFromJsonAsync<List<WaiverEntryDto>>();
        Assert.NotNull(payload);
        Assert.Empty(payload);
    }

    [Fact]
    public async Task GetWaivers_WeekZero_IsValid_Returns200()
    {
        var client = _factory.CreateClient();
        var res = await client.GetAsync("/api/leagues/sleeper/demo-league/waivers?week=0");

        res.EnsureSuccessStatusCode();
        Assert.Equal(0, _factory.SleeperProvider.LastWeekRequested);
    }

    [Fact]
    public async Task GetWaivers_ValidWeek_PassesThroughToProvider()
    {
        var client = _factory.CreateClient();
        var res = await client.GetAsync("/api/leagues/sleeper/demo-league/waivers?week=7");

        res.EnsureSuccessStatusCode();
        Assert.Equal(7, _factory.SleeperProvider.LastWeekRequested);
    }

    [Fact]
    public async Task GetWaivers_OmittedWeek_PassesNullToProvider()
    {
        var client = _factory.CreateClient();
        var res = await client.GetAsync("/api/leagues/sleeper/demo-league/waivers");

        res.EnsureSuccessStatusCode();
        Assert.Null(_factory.SleeperProvider.LastWeekRequested);
    }

    private sealed record LeaguePayload(
        string leagueId,
        string name,
        int season,
        string platform,
        string sport
    );
}
