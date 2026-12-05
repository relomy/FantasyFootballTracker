using System.Net.Http;
using FantasyFootball.Application.Dtos;
using FantasyFootball.Infrastructure.Players;
using FantasyFootball.Infrastructure.Tests.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace FantasyFootball.Infrastructure.Tests.Players;

public sealed class SleeperPlayerResolverTests : IAsyncLifetime
{
    // Mirrors the live Sleeper payload behind #103: the KC running back carries a "III" suffix and
    // no espn_id, so ESPN's "Kenneth Walker III" must be resolved by name; a same-name free-agent
    // WR without the suffix also exists.
    private const string SameNamePayload = """
        {
          "8151": { "full_name":"Kenneth Walker III", "position":"RB", "team":"KC" },
          "4634": { "full_name":"Kenneth Walker", "position":"WR", "team":null, "espn_id":2971595 }
        }
        """;

    private readonly StubHttpMessageHandler _handler = new();
    private readonly HttpClient _http;
    private readonly string _dir = Path.Combine(
        Path.GetTempPath(),
        "fftracker-tests",
        Guid.NewGuid().ToString("N")
    );
    private readonly SleeperPlayersCatalog _catalog;
    private readonly SleeperPlayerResolver _resolver;

    public SleeperPlayerResolverTests()
    {
        _handler.AddJson("v1/players/nfl", SameNamePayload, etag: "\"tag-103\"");
        _http = new HttpClient(_handler, disposeHandler: false)
        {
            BaseAddress = new Uri("https://api.sleeper.app/"),
        };

        var ranker = new FuzzyPlayerSearchRanker();
        _catalog = new SleeperPlayersCatalog(
            new FakeFactory(_http),
            Options.Create(
                new SleeperStoreOptions
                {
                    Directory = _dir,
                    FileName = "players-nfl.json.gz",
                    MetaFileName = "players-nfl.meta.json",
                    Compressed = true,
                    MaxAgeHours = 24,
                }
            ),
            NullLogger<SleeperPlayersCatalog>.Instance,
            ranker
        );
        _resolver = new SleeperPlayerResolver(
            _catalog,
            ranker,
            NullLogger<SleeperPlayerResolver>.Instance
        );
    }

    // Warm explicitly: production warms via PlayersCatalogWarmupHostedService, and a cold
    // GetSnapshotAsync re-enters the catalog's non-reentrant gate through WarmAsync.
    public Task InitializeAsync() => _catalog.WarmAsync();

    public Task DisposeAsync()
    {
        _http.Dispose();
        _handler.Dispose();
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }

        return Task.CompletedTask;
    }

    [Fact]
    public async Task Suffixed_espn_name_resolves_to_suffixed_player_not_suffixless_namesake()
    {
        var match = await _resolver.ResolveByNameAndMeta("Kenneth Walker III", "RB", "KC");

        Assert.NotNull(match);
        Assert.Equal("8151", match.Player.PlayerId);
        Assert.Equal(MatchConfidence.High, match.Confidence);
    }

    [Fact]
    public async Task Suffixless_espn_name_breaks_same_name_tie_by_position_and_team()
    {
        var match = await _resolver.ResolveByNameAndMeta("Kenneth Walker", "RB", "KC");

        Assert.NotNull(match);
        Assert.Equal("8151", match.Player.PlayerId);
        // Only metadata separates the namesakes, so the guess must not be learned (#21).
        Assert.Equal(MatchConfidence.Low, match.Confidence);
    }

    [Fact]
    public async Task Same_name_collision_still_resolves_suffixless_player_by_its_meta()
    {
        var match = await _resolver.ResolveByNameAndMeta("Kenneth Walker", "WR", null);

        Assert.NotNull(match);
        Assert.Equal("4634", match.Player.PlayerId);
        // Meta alone separates the two, so the guess must not be learned (#21).
        Assert.Equal(MatchConfidence.Low, match.Confidence);
    }

    private sealed class FakeFactory(HttpClient http) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => http;
    }
}
