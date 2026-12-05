using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using FantasyFootball.Application.Abstractions;
using FantasyFootball.Infrastructure.Providers.Espn;
using FantasyFootball.Infrastructure.Tests.Http;
using Microsoft.Extensions.Caching.Memory;
using Xunit;

namespace FantasyFootball.Infrastructure.Tests;

public sealed class EspnApiClientTests : IDisposable
{
    private const string League = "apis/v3/games/ffl/seasons/2025/segments/0/leagues/123";
    private readonly string _dataDir = Path.Combine(
        Path.GetTempPath(),
        $"espn-client-tests-{Guid.NewGuid():N}"
    );
    private readonly StubHttpMessageHandler _stub = new();
    private readonly HttpClient _http;
    private readonly MemoryCache _cache = new(new MemoryCacheOptions());
    private readonly EspnApiClient _client;

    public EspnApiClientTests()
    {
        _http = new HttpClient(_stub, disposeHandler: false);
        _stub.AddJson($"{League}?view=mSettings&view=mTeam&view=mTeamOwners", "{}");
        _client = new EspnApiClient(new FakeFactory(_http), _cache, new FakePaths(_dataDir));
    }

    public void Dispose()
    {
        _http.Dispose();
        _stub.Dispose();
        _cache.Dispose();
        if (Directory.Exists(_dataDir))
            Directory.Delete(_dataDir, recursive: true);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{ "teams": null }""")]
    [InlineData("""{ "teams": {} }""")]
    public async Task GetRostersAsync_Throws_When_Teams_Array_Is_Missing_Or_Malformed(string json)
    {
        // A payload without a teams array is not a league with no teams (docs/adr/0004).
        _stub.AddJson($"{League}?view=mRoster", json);

        await Assert.ThrowsAsync<JsonException>(() =>
            _client.GetRostersAsync(2025, "123", CancellationToken.None)
        );
    }

    [Fact]
    public async Task GetRostersAsync_Returns_Empty_For_A_League_With_No_Teams()
    {
        _stub.AddJson($"{League}?view=mRoster", """{ "teams": [] }""");

        var teams = await _client.GetRostersAsync(2025, "123", CancellationToken.None);

        Assert.Empty(teams);
    }

    private sealed class FakeFactory(HttpClient http) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => http;
    }

    private sealed class FakePaths(string dir) : IAppDataPathProvider
    {
        public string GetDataDirectory() => dir;
    }
}
