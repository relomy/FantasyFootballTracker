using System.IO;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using FantasyFootball.Application.Abstractions;
using FantasyFootball.Infrastructure.Providers.Espn;
using FantasyFootball.Infrastructure.Tests.Http;
using Microsoft.Extensions.Caching.Memory;
using Xunit;

namespace FantasyFootball.Infrastructure.Tests;

// The free agent and waiver pool read: request, paging, de-duplication and failures.
public sealed class EspnApiClientPoolTests : IDisposable
{
    private const string Kona =
        "apis/v3/games/ffl/seasons/2025/segments/0/leagues/123?view=kona_player_info";
    private readonly string _dataDir = Path.Combine(
        Path.GetTempPath(),
        $"espn-pool-client-tests-{Guid.NewGuid():N}"
    );
    private readonly StubHttpMessageHandler _stub = new();
    private readonly HttpClient _http;
    private readonly MemoryCache _cache = new(new MemoryCacheOptions());

    public EspnApiClientPoolTests()
    {
        _http = new HttpClient(_stub, disposeHandler: false)
        {
            BaseAddress = new Uri("https://lm-api-reads.fantasy.espn.com/"),
        };
    }

    public void Dispose()
    {
        _http.Dispose();
        _stub.Dispose();
        _cache.Dispose();
        if (Directory.Exists(_dataDir))
            Directory.Delete(_dataDir, recursive: true);
    }

    private EspnApiClient Client(int pageSize = 1000) =>
        new(new FakeFactory(_http), _cache, new FakePaths(_dataDir)) { PoolPageSize = pageSize };

    [Fact]
    public async Task Sends_The_Status_Filter_And_Page_Window_In_The_Fantasy_Filter_Header()
    {
        _stub.AddJson(Kona, """{ "players": [] }""");

        await Client(25).GetFreeAgentsAndWaiversAsync(2025, "123", CancellationToken.None);

        var filter = JsonElement.Parse(Assert.Single(_stub.FantasyFilters)).GetProperty("players");
        Assert.Equal(
            ["FREEAGENT", "WAIVERS"],
            filter
                .GetProperty("filterStatus")
                .GetProperty("value")
                .EnumerateArray()
                .Select(s => s.GetString())
        );
        Assert.Equal(
            (25, 0),
            (filter.GetProperty("limit").GetInt32(), filter.GetProperty("offset").GetInt32())
        );
        Assert.False(filter.GetProperty("sortPercOwned").GetProperty("sortAsc").GetBoolean());
    }

    [Fact]
    public async Task Pages_Until_A_Short_Page_And_Removes_A_Player_Seen_On_Two_Pages()
    {
        _stub.AddResponder(Kona, request =>
        {
            var offset = JsonElement
                .Parse(request.Headers.GetValues("X-Fantasy-Filter").Single())
                .GetProperty("players")
                .GetProperty("offset")
                .GetInt32();
            var json =
                offset == 0
                    ? """{ "players": [ { "id": 1 }, { "id": 2 } ] }"""
                    : """{ "players": [ { "id": 2 } ] }""";
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json"),
            };
        });

        var pool = await Client(2)
            .GetFreeAgentsAndWaiversAsync(2025, "123", CancellationToken.None);

        Assert.Equal([1L, 2L], pool.Select(p => p.Id));
        Assert.Equal(2, _stub.FantasyFilters.Count);
    }

    [Fact]
    public async Task Throws_When_A_Full_Page_Never_Ends_Within_The_Page_Cap()
    {
        _stub.AddJson(Kona, """{ "players": [ { "id": 1 } ] }""");

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Client(1).GetFreeAgentsAndWaiversAsync(2025, "123", CancellationToken.None)
        );
        Assert.Equal(10, _stub.FantasyFilters.Count);
    }

    [Fact]
    public async Task Throws_On_A_Failed_Read()
    {
        _stub.AddJson(Kona, "{}", HttpStatusCode.InternalServerError);

        await Assert.ThrowsAsync<HttpRequestException>(() =>
            Client().GetFreeAgentsAndWaiversAsync(2025, "123", CancellationToken.None)
        );
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{ "players": null }""")]
    public async Task Throws_When_The_Players_Array_Is_Missing(string json)
    {
        _stub.AddJson(Kona, json);

        await Assert.ThrowsAsync<JsonException>(() =>
            Client().GetFreeAgentsAndWaiversAsync(2025, "123", CancellationToken.None)
        );
    }

    private sealed class FakePaths(string dir) : IAppDataPathProvider
    {
        public string GetDataDirectory() => dir;
    }
}
