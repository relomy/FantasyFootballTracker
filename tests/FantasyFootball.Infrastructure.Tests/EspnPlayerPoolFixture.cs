using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using FantasyFootball.Application.Abstractions;
using FantasyFootball.Application.Configuration;
using FantasyFootball.Application.Dtos;
using FantasyFootball.Infrastructure.Configuration;
using FantasyFootball.Infrastructure.Providers.Espn;
using FantasyFootball.Infrastructure.Tests.Http;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace FantasyFootball.Infrastructure.Tests;

/// <summary>
/// The real <see cref="EspnApiClient"/> and <see cref="EspnPlayerMapper"/> over a stubbed ESPN that
/// honours the X-Fantasy-Filter's <c>filterStatus</c>, <c>limit</c> and <c>offset</c>, a settable
/// clock, and a small canonical world (Fixtures/espn-kona-player-info.json):
/// <list type="bullet">
/// <item>the crosswalk maps ESPN 1001–1005 to c1001–c1005, D/ST -16026 to c-dst, 1008 to c-twice;</item>
/// <item>1006 has no crosswalk entry and maps by name to c1006 (a rookie without an ESPN id);</item>
/// <item>1007 maps to nobody; 1009 maps by name to c-twice too, so c-twice is claimed twice;</item>
/// <item>c-none is a canonical player ESPN does not list.</item>
/// </list>
/// </summary>
internal sealed class EspnPlayerPoolFixture : IDisposable
{
    public const int Season = 2026;

    /// <summary>The recorded, synthetic kona_player_info payload: the whole league pool.</summary>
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
        _http = new HttpClient(Stub, disposeHandler: false)
        {
            BaseAddress = new Uri("https://lm-api-reads.fantasy.espn.com/"),
        };
        _cache = new MemoryCache(new MemoryCacheOptions());
        PoolCache = new EspnPlayerPoolCache(Clock);
    }

    public StubHttpMessageHandler Stub { get; } = new();

    public ManualClock Clock { get; } = new();

    /// <summary>The process-wide pool cache, shared by every pool this fixture creates.</summary>
    public EspnPlayerPoolCache PoolCache { get; }

    /// <summary>The crosswalk every pool maps through; it counts learn attempts.</summary>
    public CanonicalCrosswalk Crosswalk { get; } = new();

    public RecordingLogger<EspnPlayerPool> PoolLog { get; } = new();

    public RecordingLogger<EspnPlayerMapper> MapperLog { get; } = new();

    public static string KonaPath(string leagueId) =>
        $"apis/v3/games/ffl/seasons/{Season}/segments/0/leagues/{leagueId}?view=kona_player_info";

    /// <summary>Serves <paramref name="json"/> as the league's pool, filtered and paged like ESPN.</summary>
    public void ServeKona(
        string leagueId,
        string json,
        HttpStatusCode status = HttpStatusCode.OK
    ) =>
        Stub.AddResponder(
            KonaPath(leagueId),
            request => new HttpResponseMessage(status)
            {
                Content = new StringContent(
                    status == HttpStatusCode.OK ? Select(json, request) : json,
                    Encoding.UTF8,
                    "application/json"
                ),
            }
        );

    /// <summary>The X-Fantasy-Filter of each pool read, in request order.</summary>
    public IReadOnlyList<JsonElement> Filters =>
        Stub
            .FantasyFilters.Select(f => JsonDocument.Parse(f).RootElement.GetProperty("players"))
            .ToList();

    public EspnPlayerPool CreatePool(int pageSize = 1000) =>
        new(
            new EspnApiClient(new FakeFactory(_http), _cache, new FixedPaths(_dataDir))
            {
                PoolPageSize = pageSize,
            },
            Options.Create(
                new EspnOptions
                {
                    Season = Season,
                    EspnS2 = "",
                    Swid = "",
                }
            ),
            new EspnPlayerMapper(Crosswalk, new CanonicalResolver(), MapperLog),
            PoolCache,
            PoolLog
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
        PoolCache.Dispose();
        if (Directory.Exists(_dataDir))
            Directory.Delete(_dataDir, recursive: true);
    }

    // What ESPN answers for a filter: the entries whose status it asks for, one page of them.
    private static string Select(string json, HttpRequestMessage request)
    {
        var root = JsonNode.Parse(json)!.AsObject();
        if (root["players"] is not JsonArray all)
            return json;
        var filter = JsonNode.Parse(request.Headers.GetValues("X-Fantasy-Filter").Single())![
            "players"
        ]!;
        var statuses = filter["filterStatus"]!["value"]!
            .AsArray()
            .Select(s => s!.GetValue<string>())
            .ToHashSet();
        var offset = filter["offset"]?.GetValue<int>() ?? 0;
        var limit = filter["limit"]?.GetValue<int>() ?? int.MaxValue;
        var page = all.Where(p => statuses.Contains(p!["status"]!.GetValue<string>()))
            .Skip(offset)
            .Take(limit)
            .Select(p => p!.DeepClone());
        return new JsonObject { ["players"] = new JsonArray([.. page]) }.ToJsonString();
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

    internal sealed class CanonicalCrosswalk : IPlayerIdCrosswalk
    {
        private int _learnCalls;

        public int LearnCalls => _learnCalls;

        private static readonly Dictionary<string, string> ByEspnId = new()
        {
            ["1001"] = "c1001",
            ["1002"] = "c1002",
            ["1003"] = "c1003",
            ["1004"] = "c1004",
            ["1005"] = "c1005",
            ["1008"] = "c-twice",
            ["-16026"] = "c-dst",
        };

        public string? MapEspnToInternal(string espnPlayerId) =>
            ByEspnId.GetValueOrDefault(espnPlayerId);

        public IReadOnlyList<string> MapEspnToInternal(IEnumerable<string> espnPlayerIds) =>
            espnPlayerIds.Select(MapEspnToInternal).OfType<string>().ToList();

        public bool TryLearnEspnToInternal(string espnPlayerId, string internalId)
        {
            Interlocked.Increment(ref _learnCalls);
            return true;
        }
    }

    private sealed class CanonicalResolver : IPlayerResolver
    {
        private static readonly Dictionary<string, PlayerDto> Players = new[]
        {
            new PlayerDto("c1001", "Waiver Claimonly", "WR", "LAR"),
            new PlayerDto("c1002", "Undated Waiver", "RB", "SEA"),
            new PlayerDto("c1003", "Free Addnow", "TE", "DET"),
            new PlayerDto("c1004", "Rostered Elsewhere", "QB", "DET"),
            new PlayerDto("c1005", "Split Flags", "WR", "KC"),
            new PlayerDto("c1006", "Rookie Noespnid", "RB", "GB"),
            new PlayerDto("c-twice", "Same Name", "WR", "PHI"),
            new PlayerDto("c-dst", "Seattle Seahawks", "DEF", "SEA"),
            new PlayerDto("c-none", "Not Listed", "WR", "NE"),
        }.ToDictionary(p => p.PlayerId);

        public Task<PlayerDto?> ResolveByInternalId(
            string playerId,
            CancellationToken ct = default
        ) => Task.FromResult(Players.GetValueOrDefault(playerId));

        public Task<NameMatch?> ResolveByNameAndMeta(
            string fullName,
            string? position = null,
            string? nflTeam = null,
            CancellationToken ct = default
        )
        {
            ct.ThrowIfCancellationRequested();
            var match = Players.Values.FirstOrDefault(p =>
                p.PlayerId is "c1006" or "c-twice" && p.FullName == fullName
            );
            return Task.FromResult(
                match is null ? null : new NameMatch(match, MatchConfidence.High)
            );
        }
    }
}
