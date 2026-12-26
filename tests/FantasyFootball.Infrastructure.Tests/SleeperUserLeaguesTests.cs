using System.Net;
using FantasyFootball.Infrastructure.Providers.Sleeper;
using FantasyFootball.Infrastructure.Tests.Http;

namespace FantasyFootball.Infrastructure.Tests;

public sealed class SleeperUserLeaguesTests : IDisposable
{
    private const string UserId = "1000000000000000901";
    private const string LeaguesPath = $"v1/user/{UserId}/leagues/nfl/2026";

    private readonly StubHttpMessageHandler _handler = new();
    private readonly HttpClient _http;

    public SleeperUserLeaguesTests()
    {
        _http = new HttpClient(_handler) { BaseAddress = new Uri("https://api.sleeper.app/") };
        var user = $$"""{ "user_id": "{{UserId}}" }""";
        _handler.AddJson("v1/user/someone", user);
        _handler.AddJson($"v1/user/{UserId}", user);
        _handler.AddJson(
            "v1/state/nfl",
            """{ "season_type": "regular", "league_season": "2026" }"""
        );
        _handler.AddJson(
            LeaguesPath,
            """
            [
              { "league_id": "1000000000000000902", "name": "Alpha", "season": "2026", "sport": "nfl" },
              { "league_id": "1000000000000000903", "name": "Beta", "season": "2026", "sport": "nfl" }
            ]
            """
        );
    }

    public void Dispose()
    {
        _http.Dispose();
        _handler.Dispose();
    }

    [Theory]
    [InlineData("someone")]
    [InlineData(UserId)]
    public async Task ListAsync_Lists_the_current_season_leagues_by_username_or_user_id(string who)
    {
        var result = await SleeperUserLeagues.ListAsync(_http, who);

        Assert.NotNull(result);
        Assert.Equal(2026, result.Season);
        Assert.Equal(
            [
                new SleeperUserLeague("1000000000000000902", "Alpha"),
                new SleeperUserLeague("1000000000000000903", "Beta"),
            ],
            result.Leagues
        );
        // The handle is resolved first; the leagues endpoint only ever sees the user id.
        Assert.Equal([$"v1/user/{who}", "v1/state/nfl", LeaguesPath], _handler.RequestedPaths);
    }

    [Fact]
    public async Task ListAsync_Returns_null_for_an_unknown_user()
    {
        _handler.AddJson("v1/user/nobody", "null");

        Assert.Null(await SleeperUserLeagues.ListAsync(_http, "nobody"));
    }

    [Fact]
    public async Task ListAsync_Returns_an_empty_list_for_a_user_with_no_leagues()
    {
        _handler.AddJson(LeaguesPath, "[]");

        var result = await SleeperUserLeagues.ListAsync(_http, "someone");

        Assert.NotNull(result);
        Assert.Empty(result.Leagues);
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.OK)]
    public async Task ListAsync_Throws_when_Sleeper_gives_no_league_list(HttpStatusCode status)
    {
        _handler.AddJson(LeaguesPath, "null", status);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            SleeperUserLeagues.ListAsync(_http, "someone")
        );
    }

    [Theory]
    [InlineData("v1/user/someone")]
    [InlineData("v1/state/nfl")]
    [InlineData(LeaguesPath)]
    public async Task ListAsync_Throws_when_a_request_fails(string path)
    {
        _handler.AddJson(path, "null", HttpStatusCode.InternalServerError);

        await Assert.ThrowsAsync<HttpRequestException>(() =>
            SleeperUserLeagues.ListAsync(_http, "someone")
        );
    }

    [Fact]
    public async Task ListAsync_Throws_when_the_state_names_no_season()
    {
        _handler.AddJson("v1/state/nfl", """{ "season_type": "off" }""");

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            SleeperUserLeagues.ListAsync(_http, "someone")
        );
    }
}
