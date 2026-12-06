using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Ownership;
using FantasyFootball.Application.Trending;

namespace FantasyFootball.Api.Tests;

public sealed class TrendingApiTests : IClassFixture<ApiTestFactory>
{
    // Mirror the API's JSON contract: camelCase strings for enums (e.g. the ownership headline).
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
    public async Task Trending_result_serializes_the_compact_ownership_summary()
    {
        var response = await _factory.CreateClient().GetAsync("/api/trending/players");

        var body = await response.Content.ReadFromJsonAsync<TrendingPlayersDto>(Json);
        var ownership = body!.Adds.Items.Single().Ownership;

        Assert.NotNull(ownership);
        Assert.Equal(OwnershipHeadline.OwnedInSome, ownership.Headline);
        Assert.Equal(1, ownership.OwnedLeagues);
        Assert.Equal(3, ownership.CheckedLeagues);
        Assert.Equal("League One", ownership.OwnedIn.Single().LeagueName);
        Assert.Equal(
            [LeagueAvailabilityState.FreeAgent, LeagueAvailabilityState.OnWaivers],
            ownership.AvailableIn.Select(a => a.State)
        );
        Assert.Equal(
            [null, DateTimeOffset.Parse("2026-08-18T07:00:00Z", CultureInfo.InvariantCulture)],
            ownership.AvailableIn.Select(a => a.WaiverClearsAt)
        );
        // Ownership freshness is carried separately from the trending signal's freshness.
        Assert.NotEqual(body.Adds.FetchedAtUtc, ownership.AsOfUtc);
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
