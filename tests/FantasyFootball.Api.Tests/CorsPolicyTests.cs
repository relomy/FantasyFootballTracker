namespace FantasyFootball.Api.Tests;

public class CorsPolicyTests : IClassFixture<ApiTestFactory>
{
    private readonly ApiTestFactory _factory;

    public CorsPolicyTests(ApiTestFactory factory) => _factory = factory;

    [Fact]
    public async Task Preflight_From_Allowed_Origin_Is_Permitted()
    {
        var client = _factory.CreateClient();
        const string allowedOrigin = "http://localhost:5173";

        using var request = new HttpRequestMessage(HttpMethod.Options, "/api/health");
        request.Headers.Add("Origin", allowedOrigin);
        request.Headers.Add("Access-Control-Request-Method", "GET");

        var res = await client.SendAsync(request);

        Assert.True(res.Headers.Contains("Access-Control-Allow-Origin"));
        Assert.Equal(
            allowedOrigin,
            res.Headers.GetValues("Access-Control-Allow-Origin").Single()
        );
    }

    [Fact]
    public async Task Preflight_From_Disallowed_Origin_Is_Rejected()
    {
        var client = _factory.CreateClient();

        using var request = new HttpRequestMessage(HttpMethod.Options, "/api/health");
        request.Headers.Add("Origin", "http://evil.example.com");
        request.Headers.Add("Access-Control-Request-Method", "GET");

        var res = await client.SendAsync(request);

        Assert.False(res.Headers.Contains("Access-Control-Allow-Origin"));
    }
}
