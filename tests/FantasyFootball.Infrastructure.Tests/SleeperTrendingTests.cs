using FantasyFootball.Infrastructure.Providers.Sleeper;
using FantasyFootball.Infrastructure.Tests.Http;
using Microsoft.Extensions.Logging.Abstractions;

namespace FantasyFootball.Infrastructure.Tests;

public sealed class SleeperTrendingTests
{
    [Theory]
    [InlineData("add", 24, 25)]
    [InlineData("drop", 168, 10)]
    public async Task GetTrendingAsync_Parses_activity_and_requests_documented_endpoint(
        string activityType,
        int lookbackHours,
        int limit
    )
    {
        using var handler = new StubHttpMessageHandler();
        handler.AddJson(
            $"v1/players/nfl/trending/{activityType}?lookback_hours={lookbackHours}&limit={limit}",
            """
            [
              { "player_id": "p-2", "count": 17 },
              { "player_id": "p-1", "count": 23 }
            ]
            """
        );
        using var http = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://api.sleeper.app/"),
        };
        var sut = new SleeperApiClient(http, NullLogger<SleeperApiClient>.Instance);

        var result = await sut.GetTrendingAsync(activityType, lookbackHours, limit);

        Assert.Collection(
            result,
            item =>
            {
                Assert.Equal("p-2", item.PlayerId);
                Assert.Equal(17, item.Count);
            },
            item =>
            {
                Assert.Equal("p-1", item.PlayerId);
                Assert.Equal(23, item.Count);
            }
        );
        Assert.Equal(
            $"v1/players/nfl/trending/{activityType}?lookback_hours={lookbackHours}&limit={limit}",
            handler.RequestedPaths.Single()
        );
    }

    [Fact]
    public async Task GetTrendingAsync_Returns_empty_for_empty_response()
    {
        using var handler = new StubHttpMessageHandler();
        handler.AddJson("v1/players/nfl/trending/add?lookback_hours=24&limit=25", "null");
        using var http = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://api.sleeper.app/"),
        };
        var sut = new SleeperApiClient(http, NullLogger<SleeperApiClient>.Instance);

        var result = await sut.GetTrendingAsync("add", 24, 25);

        Assert.Empty(result);
    }
}
