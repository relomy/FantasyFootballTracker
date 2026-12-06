using System.Net;
using System.Net.Http;
using FantasyFootball.Application.Abstractions;
using FantasyFootball.Application.Configuration;
using FantasyFootball.Infrastructure.Configuration;
using FantasyFootball.Infrastructure.Providers.Espn;
using FantasyFootball.Infrastructure.Tests.Http;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace FantasyFootball.Infrastructure.Tests;

/// <summary>
/// The real <see cref="EspnApiClient"/> over stubbed HTTP, a memory cache on a settable clock,
/// and a crosswalk mapping canonical "c{espnId}" ids (plus "c-dst") to ESPN ids.
/// </summary>
internal sealed class EspnPlayerPoolFixture : IDisposable
{
    public const int Season = 2026;

    /// <summary>The recorded, synthetic kona_player_info payload.</summary>
    public static string Kona { get; } =
        File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory, "Fixtures", "espn-kona-player-info.json")
        );

    private readonly string _dataDir = Path.Combine(
        Path.GetTempPath(),
        $"espn-pool-tests-{Guid.NewGuid():N}"
    );
    private readonly HttpClient _http;
    private readonly MemoryCache _cache;

    public EspnPlayerPoolFixture()
    {
        _http = new HttpClient(Stub, disposeHandler: false);
        _cache = new MemoryCache(new MemoryCacheOptions());
        PoolCache = new EspnPlayerPoolCache(Clock);
    }

    public StubHttpMessageHandler Stub { get; } = new();

    public ManualClock Clock { get; } = new();

    /// <summary>The process-wide pool cache, shared by every pool this fixture creates.</summary>
    public EspnPlayerPoolCache PoolCache { get; }

    public static string KonaPath(string leagueId) =>
        $"apis/v3/games/ffl/seasons/{Season}/segments/0/leagues/{leagueId}?view=kona_player_info";

    public void ServeKona(
        string leagueId,
        string json,
        HttpStatusCode status = HttpStatusCode.OK
    ) => Stub.AddJson(KonaPath(leagueId), json, status);

    public EspnPlayerPool CreatePool() =>
        new(
            new EspnApiClient(new FakeFactory(_http), _cache, new FixedPaths(_dataDir)),
            Options.Create(
                new EspnOptions
                {
                    Season = Season,
                    EspnS2 = "",
                    Swid = "",
                }
            ),
            new CanonicalCrosswalk(),
            PoolCache,
            NullLogger<EspnPlayerPool>.Instance
        );

    public static IOptions<LeaguesOptions> Leagues(params string[] espnLeagueIds)
    {
        var leagues = new LeaguesOptions { ["sleeper"] = ["S1"], ["ESPN"] = [.. espnLeagueIds] };
        return Options.Create(leagues);
    }

    public void Dispose()
    {
        _http.Dispose();
        Stub.Dispose();
        _cache.Dispose();
        if (Directory.Exists(_dataDir))
            Directory.Delete(_dataDir, recursive: true);
    }

    internal sealed class ManualClock : TimeProvider
    {
        private DateTimeOffset _now = new(2026, 12, 5, 23, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan by) => _now += by;
    }

    private sealed class FixedPaths(string dir) : IAppDataPathProvider
    {
        public string GetDataDirectory() => dir;
    }

    private sealed class CanonicalCrosswalk : IPlayerIdCrosswalk
    {
        public string? MapInternalToEspn(string internalId) =>
            internalId switch
            {
                "c-dst" => "-16026",
                "c-none" => null,
                _ when internalId.StartsWith('c') => internalId[1..],
                _ => null,
            };

        public string? MapEspnToInternal(string espnPlayerId) => null;

        public IReadOnlyList<string> MapEspnToInternal(IEnumerable<string> espnPlayerIds) => [];

        public bool TryLearnEspnToInternal(string espnPlayerId, string internalId) => false;
    }
}
