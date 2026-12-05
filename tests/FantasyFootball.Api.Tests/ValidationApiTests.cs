using System.Net;

namespace FantasyFootball.Api.Tests;

public class ValidationApiTests : IClassFixture<ApiTestFactory>
{
    private readonly ApiTestFactory _factory;

    public ValidationApiTests(ApiTestFactory factory) => _factory = factory;

    [Fact]
    public async Task League_endpoints_return_400_for_bad_leagueId()
    {
        var client = _factory.CreateClient();
        var res = await client.GetAsync("/api/leagues/sleeper/bad id/roster");
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);

        var res2 = await client.GetAsync("/api/leagues/sleeper/ab");
        Assert.Equal(HttpStatusCode.BadRequest, res2.StatusCode);
    }
}
