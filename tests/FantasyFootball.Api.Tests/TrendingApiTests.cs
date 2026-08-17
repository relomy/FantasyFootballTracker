using System.Net;
using System.Net.Http.Json;
using FantasyFootball.Application.Trending;

public sealed class TrendingApiTests : IClassFixture<ApiTestFactory>
{
    private readonly ApiTestFactory _factory;

    public TrendingApiTests(ApiTestFactory factory) => _factory = factory;

    [Fact]
    public async Task Trending_endpoint_uses_24_hour_and_25_result_defaults()
    {
        var response = await _factory.CreateClient().GetAsync("/api/trending/players");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(new TrendingQuery(24, 25), _factory.TrendingService.LastQuery);
        var body = await response.Content.ReadFromJsonAsync<TrendingPlayersDto>();
        Assert.NotNull(body);
        Assert.Equal("Player One", body!.Adds.Items.Single().Player.FullName);
        Assert.True(body.Drops.IsStale);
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
        var response = await _factory.CreateClient().GetAsync("/api/trending/players?lookbackHours=12");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
