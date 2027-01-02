using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Trending;

namespace FantasyFootball.Api.Tests;

public sealed class TrendingApiTests : IClassFixture<ApiTestFactory>
{
    // Mirror the API's JSON contract: camelCase strings for enums (e.g. League availability).
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    private readonly ApiTestFactory _factory;

    public TrendingApiTests(ApiTestFactory factory) => _factory = factory;

    [Fact]
    public async Task Trending_endpoint_uses_24_hour_and_25_result_defaults()
    {
        var response = await _factory.CreateClient().GetAsync("/api/trending/players");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(new TrendingQuery(24, 25), _factory.TrendingService.LastQuery);
        var body = await response.Content.ReadFromJsonAsync<TrendingPlayersDto>(Json);
        Assert.NotNull(body);
        Assert.Equal("Player One", body.Adds.Items.Single().Player.FullName);
        Assert.True(body.Drops.IsStale);
    }

    [Fact]
    public async Task Trending_result_serializes_each_leagues_ownership()
    {
        var response = await _factory.CreateClient().GetAsync("/api/trending/players");

        var body = await response.Content.ReadFromJsonAsync<TrendingPlayersDto>(Json);
        var ownership = body!.Adds.Items.Single().Ownership;

        Assert.NotNull(ownership);
        Assert.Equal(["League One", "League Two"], ownership.Select(l => l.LeagueName));
        Assert.Equal(
            [LeagueAvailabilityState.Owned, LeagueAvailabilityState.OnWaivers],
            ownership.Select(l => l.LeagueAvailability.State)
        );
        Assert.Equal("t9", ownership[0].TeamId);
        Assert.Equal(
            DateTimeOffset.Parse("2026-08-18T07:00:00Z", CultureInfo.InvariantCulture),
            ownership[1].LeagueAvailability.WaiverClearsAt
        );
    }

    [Fact]
    public async Task Trending_endpoint_passes_lookback_and_bounded_limit()
    {
        var response = await _factory
            .CreateClient()
            .GetAsync("/api/trending/players?lookbackHours=168&limit=500");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(new TrendingQuery(168, 100), _factory.TrendingService.LastQuery);
    }

    [Fact]
    public async Task Trending_endpoint_rejects_unsupported_lookback()
    {
        var response = await _factory
            .CreateClient()
            .GetAsync("/api/trending/players?lookbackHours=12");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
