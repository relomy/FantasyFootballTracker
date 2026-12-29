using System.Net.Http;
using FantasyFootball.Application.Abstractions;
using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Errors;
using FantasyFootball.Infrastructure.Configuration;
using FantasyFootball.Infrastructure.Providers.Espn;
using FantasyFootball.Infrastructure.Tests.Http;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace FantasyFootball.Infrastructure.Tests;

/// <summary>
/// Provider catch-alls degrade (log + fallback) on ordinary failures but must let cancellation
/// propagate, so a caller's abort is never reported as fabricated data (issue #108).
/// </summary>
public sealed class EspnCancellationTests : IDisposable
{
    private const string Website =
        "apis/v3/games/ffl/seasons/2025/segments/0/leagues/123?view=mSettings&view=mTeam&view=mTeamOwners";

    private readonly string _dataDir = Path.Combine(
        Path.GetTempPath(),
        $"espn-cancel-tests-{Guid.NewGuid():N}"
    );

    public void Dispose()
    {
        if (Directory.Exists(_dataDir))
        {
            Directory.Delete(_dataDir, recursive: true);
        }
    }

    private static Exception Cancelled() =>
        new OperationCanceledException(new CancellationToken(canceled: true));

    private static Exception Failure() => new HttpRequestException("ESPN down");

    private static EspnProvider CreateProvider(ScriptedClient client) =>
        new(
            client,
            EspnTestMetadata.Over(client),
            Options.Create(
                new EspnOptions
                {
                    Enabled = true,
                    Season = 2025,
                    EspnS2 = "s2",
                    Swid = "{SWID}",
                }
            ),
            new NoOpMapper(),
            new EspnActivityCache(TimeProvider.System),
            new EspnMatchupReader(
                new FakeSchedule(),
                Options.Create(
                    new EspnOptions
                    {
                        Season = 2025,
                        EspnS2 = "s2",
                        Swid = "{SWID}",
                    }
                ),
                NullLogger<EspnMatchupReader>.Instance
            ),
            null!, // defense ranks: EspnDefenseRankReaderTests
            EspnProviderTests.NoPlayoffs(),
            NullLogger<EspnProvider>.Instance
        );

    // ---- EspnProvider ----

    [Fact]
    public async Task Provider_GetLeague_propagates_cancellation()
    {
        var provider = CreateProvider(new ScriptedClient { League = Cancelled() });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            provider.GetLeagueAsync("123", CancellationToken.None)
        );
    }

    [Fact]
    public async Task Provider_GetLineupPositions_propagates_cancellation_from_the_settings_read()
    {
        var provider = CreateProvider(new ScriptedClient { LeagueWebsite = Cancelled() });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            provider.GetLineupPositionsAsync("123", CancellationToken.None)
        );
    }

    [Fact]
    public async Task Provider_GetLeague_still_falls_back_to_a_placeholder_on_other_failures()
    {
        var provider = CreateProvider(new ScriptedClient { League = Failure() });

        var league = await provider.GetLeagueAsync("123", CancellationToken.None);

        Assert.Equal("ESPN 123", league!.Name);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(null)]
    public async Task Provider_GetWaivers_propagates_cancellation_from_the_transactions_fetch(
        int? week
    )
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        var provider = CreateProvider(new ScriptedClient { Waivers = Cancelled() });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            provider.GetWaiversAsync("123", week, cts.Token)
        );
    }

    [Theory]
    [InlineData(1)]
    [InlineData(null)]
    public async Task Provider_GetWaivers_throws_ProviderUnavailable_on_other_transaction_failures(
        int? week
    )
    {
        var provider = CreateProvider(new ScriptedClient { Waivers = Failure() });

        var ex = await Assert.ThrowsAsync<ProviderUnavailableException>(() =>
            provider.GetWaiversAsync("123", week, CancellationToken.None)
        );

        Assert.IsType<HttpRequestException>(ex.InnerException);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(null)]
    public async Task Provider_GetWaivers_reads_an_unrequested_cancellation_as_a_failure(int? week)
    {
        var provider = CreateProvider(new ScriptedClient { Waivers = Cancelled() });

        var ex = await Assert.ThrowsAsync<ProviderUnavailableException>(() =>
            provider.GetWaiversAsync("123", week, CancellationToken.None)
        );

        Assert.IsType<TimeoutException>(ex.InnerException);
    }

    [Fact]
    public async Task Provider_GetWaivers_propagates_cancellation_from_the_website_lookup()
    {
        var provider = CreateProvider(new ScriptedClient { LeagueWebsite = Cancelled() });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            provider.GetWaiversAsync("123", 1, CancellationToken.None)
        );
    }

    [Fact]
    public async Task Provider_GetWaivers_still_returns_empty_when_the_website_lookup_fails()
    {
        var provider = CreateProvider(new ScriptedClient { LeagueWebsite = Failure() });

        var waivers = await provider.GetWaiversAsync("123", 1, CancellationToken.None);

        Assert.Empty(waivers);
    }

    [Fact]
    public async Task Provider_GetRosters_fails_as_unavailable_when_the_website_lookup_fails()
    {
        // A roster read names teams from the website, so without it the load fails (docs/adr/0004).
        var provider = CreateProvider(new ScriptedClient { LeagueWebsite = Failure() });

        await Assert.ThrowsAsync<ProviderUnavailableException>(() =>
            provider.GetRostersAsync("123", CancellationToken.None)
        );
    }

    // ---- EspnLeagueMetadata ----

    [Fact]
    public async Task Metadata_website_disk_cache_read_propagates_cancellation()
    {
        using var fixture = ClientFixture.Create(_dataDir);
        fixture.WriteWebsiteCacheFile("{}");
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            fixture.Metadata.GetAsync(2025, "123", cts.Token)
        );
        Assert.Empty(fixture.Stub.RequestedPaths);
    }

    [Fact]
    public async Task Metadata_website_still_refetches_when_the_disk_cache_is_corrupt()
    {
        using var fixture = ClientFixture.Create(_dataDir);
        fixture.WriteWebsiteCacheFile("not json");
        fixture.Stub.AddJson(Website, "{}");

        var site = await fixture.Metadata.GetAsync(2025, "123", CancellationToken.None);

        Assert.NotNull(site);
        Assert.Single(fixture.Stub.RequestedPaths);
    }

    [Fact]
    public async Task Metadata_website_disk_cache_write_propagates_cancellation()
    {
        using var cts = new CancellationTokenSource();
        // The memory-cache write happens after the fetch and just before the disk write, so
        // cancelling there leaves the disk write as the only cancellable work.
        using var fixture = ClientFixture.Create(_dataDir, cts);
        fixture.Stub.AddJson(Website, "{}");

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            fixture.Metadata.GetAsync(2025, "123", cts.Token)
        );
    }

    [Fact]
    public async Task Metadata_website_still_succeeds_when_the_disk_cache_cannot_be_written()
    {
        using var fixture = ClientFixture.Create(_dataDir);
        fixture.Stub.AddJson(Website, "{}");
        // A directory squatting on the cache file path makes the write fail without cancellation.
        Directory.CreateDirectory(fixture.WebsiteCachePath);

        var site = await fixture.Metadata.GetAsync(2025, "123", CancellationToken.None);

        Assert.NotNull(site);
    }

    // ---- EspnPlayerMapper ----

    [Fact]
    public async Task Mapper_fallback_propagates_cancellation()
    {
        var mapper = CreateMapper(new ScriptedResolver(Cancelled()));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            mapper.Map(new EspnPlayerRef("1", "Alice Runner", "RB", "SF"), CancellationToken.None)
        );
    }

    [Fact]
    public async Task Mapper_fallback_still_degrades_to_a_miss_on_other_failures()
    {
        var mapper = CreateMapper(new ScriptedResolver(new InvalidOperationException("boom")));

        var mapping = await mapper.Map(
            new EspnPlayerRef("1", "Alice Runner", "RB", "SF"),
            CancellationToken.None
        );

        Assert.Equal(EspnMappingOutcome.FallbackMiss, mapping.Outcome);
    }

    private static EspnPlayerMapper CreateMapper(IPlayerResolver resolver) =>
        new(new EmptyCrosswalk(), resolver, NullLogger<EspnPlayerMapper>.Instance);

    private sealed class ClientFixture : IDisposable
    {
        private readonly HttpClient _http;
        private readonly IMemoryCache _cache;

        private ClientFixture(string dataDir, CancellationTokenSource? cancelOnCacheWrite)
        {
            var memory = new MemoryCache(new MemoryCacheOptions());
            _cache = cancelOnCacheWrite is null
                ? memory
                : new CancellingCache(memory, cancelOnCacheWrite);
            Stub = new StubHttpMessageHandler();
            _http = new HttpClient(Stub, disposeHandler: false)
            {
                BaseAddress = new Uri("https://lm-api-reads.fantasy.espn.com/"),
            };
            Metadata = new EspnLeagueMetadata(
                new EspnApiClient(new FakeFactory(_http)),
                _cache,
                new FixedPaths(dataDir)
            );
            WebsiteCachePath = Path.Combine(dataDir, "espn", "leagues", "2025-123-website.json");
        }

        public StubHttpMessageHandler Stub { get; }

        public EspnLeagueMetadata Metadata { get; }

        public string WebsiteCachePath { get; }

        public static ClientFixture Create(
            string dataDir,
            CancellationTokenSource? cancelOnCacheWrite = null
        ) => new(dataDir, cancelOnCacheWrite);

        public void WriteWebsiteCacheFile(string json) => File.WriteAllText(WebsiteCachePath, json);

        public void Dispose()
        {
            _http.Dispose();
            Stub.Dispose();
            _cache.Dispose();
        }
    }

    private sealed class CancellingCache(IMemoryCache inner, CancellationTokenSource cts)
        : IMemoryCache
    {
        public bool TryGetValue(object key, out object? value) => inner.TryGetValue(key, out value);

        public ICacheEntry CreateEntry(object key)
        {
            cts.Cancel();
            return inner.CreateEntry(key);
        }

        public void Remove(object key) => inner.Remove(key);

        public void Dispose() => inner.Dispose();
    }

    private sealed class FixedPaths(string dir) : IAppDataPathProvider
    {
        public string GetDataDirectory() => dir;
    }

    /// <summary>Succeeds with empty data except where a failure is scripted.</summary>
    private sealed class ScriptedClient : IEspnClient
    {
        public Exception? League { get; init; }

        public Exception? Waivers { get; init; }

        public Exception? LeagueWebsite { get; init; }

        public Task<IReadOnlyList<EspnPoolPlayer>> GetFreeAgentsAndWaiversAsync(
            int season,
            string leagueId,
            CancellationToken ct
        ) => throw new NotSupportedException();

        public Task<EspnLeague> GetLeagueAsync(int season, string leagueId, CancellationToken ct) =>
            League is null
                ? Task.FromResult(
                    new EspnLeague
                    {
                        SeasonId = season,
                        Status = new EspnStatus { FirstScoringPeriod = 1, LatestScoringPeriod = 1 },
                    }
                )
                : Task.FromException<EspnLeague>(League);

        public Task<IReadOnlyList<EspnTeamRoster>> GetRostersAsync(
            int season,
            string leagueId,
            EspnLeagueView league,
            CancellationToken ct
        ) => Task.FromResult<IReadOnlyList<EspnTeamRoster>>([]);

        public Task<List<EspnTransaction>> GetWaiversAsync(
            int season,
            string leagueId,
            int? scoringPeriodId,
            CancellationToken ct
        ) =>
            Waivers is null
                ? Task.FromResult(new List<EspnTransaction>())
                : Task.FromException<List<EspnTransaction>>(Waivers);

        public Task<EspnLeagueWebsite?> GetLeagueWebsiteAsync(
            int season,
            string leagueId,
            CancellationToken ct
        ) =>
            LeagueWebsite is null
                ? Task.FromResult<EspnLeagueWebsite?>(new EspnLeagueWebsite())
                : Task.FromException<EspnLeagueWebsite?>(LeagueWebsite);
    }

    private sealed class NoOpMapper : IEspnPlayerMapper
    {
        public Task<EspnMapping> Map(EspnPlayerRef reference, CancellationToken ct = default) =>
            Task.FromResult(new EspnMapping(null, EspnMappingOutcome.Unmapped));

        public Task<EspnMapping> Map(
            EspnPlayerRef reference,
            EspnMappingMode mode,
            CancellationToken ct = default
        ) => Map(reference, ct);
    }

    private sealed class EmptyCrosswalk : IPlayerIdCrosswalk
    {
        public string? MapEspnToInternal(string espnPlayerId) => null;

        public IReadOnlyList<string> MapEspnToInternal(IEnumerable<string> espnPlayerIds) => [];

        public bool TryLearnEspnToInternal(string espnPlayerId, string internalId) => false;
    }

    private sealed class ScriptedResolver(Exception nameFailure) : IPlayerResolver
    {
        public Task<PlayerDto?> ResolveByInternalId(
            string playerId,
            CancellationToken ct = default
        ) => Task.FromResult<PlayerDto?>(null);

        public Task<NameMatch?> ResolveByNameAndMeta(
            string fullName,
            string? position = null,
            string? nflTeam = null,
            CancellationToken ct = default
        ) => Task.FromException<NameMatch?>(nameFailure);
    }
}
