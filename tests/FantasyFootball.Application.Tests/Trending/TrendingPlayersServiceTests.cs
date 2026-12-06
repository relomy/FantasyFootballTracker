using System.Globalization;
using FantasyFootball.Application.Players;
using FantasyFootball.Application.Trending;

namespace FantasyFootball.Application.Tests.Trending;

public sealed class TrendingPlayersServiceTests
{
    [Fact]
    public async Task GetAsync_hydrates_canonical_players_and_reports_omitted_ids()
    {
        var source = new FakeSource
        {
            Values = [new TrendingSignalEntry("known", 8), new TrendingSignalEntry("missing", 7)],
        };
        var clock = new FakeClock(
            DateTimeOffset.Parse("2026-08-17T12:00:00Z", CultureInfo.InvariantCulture)
        );
        var sut = new TrendingPlayersService(
            source,
            new FakeCatalog("known"),
            new TrendingCacheOptions { Freshness = TimeSpan.FromMinutes(5) },
            clock
        );

        var result = await sut.GetAsync(new TrendingQuery(24, 25));

        var add = Assert.Single(result.Adds.Items);
        Assert.Equal("known", add.Player.PlayerId);
        Assert.Equal(8, add.ActivityCount);
        Assert.Equal(1, result.Adds.OmittedCount);

        // The drops section is awaited separately from adds; assert it too.
        var drop = Assert.Single(result.Drops.Items);
        Assert.Equal("known", drop.Player.PlayerId);
        Assert.Equal(1, result.Drops.OmittedCount);
        Assert.False(result.Adds.IsStale);
        Assert.Equal(
            DateTimeOffset.Parse("2026-08-17T12:00:00Z", CultureInfo.InvariantCulture),
            result.Adds.FetchedAtUtc
        );
    }

    [Fact]
    public async Task GetAsync_uses_independent_cache_entries_and_stale_fallback()
    {
        var source = new FakeSource { Values = [new TrendingSignalEntry("known", 8)] };
        var clock = new FakeClock(
            DateTimeOffset.Parse("2026-08-17T12:00:00Z", CultureInfo.InvariantCulture)
        );
        var sut = new TrendingPlayersService(
            source,
            new FakeCatalog("known"),
            new TrendingCacheOptions { Freshness = TimeSpan.FromMinutes(5) },
            clock
        );

        var first = await sut.GetAsync(new TrendingQuery(24, 25));
        Assert.False(first.Adds.IsStale);
        Assert.False(first.Drops.IsStale);
        Assert.Equal(2, source.Calls.Count);

        clock.Now = clock.Now.AddMinutes(6);
        source.ThrowTimeout = true;

        var stale = await sut.GetAsync(new TrendingQuery(24, 25));

        Assert.True(stale.Adds.IsStale);
        Assert.True(stale.Drops.IsStale);
        Assert.Equal(4, source.Calls.Count);
    }

    [Fact]
    public async Task GetAsync_marks_first_load_failure_unavailable()
    {
        var source = new FakeSource { ThrowOnCall = true };
        var sut = new TrendingPlayersService(
            source,
            new FakeCatalog(),
            new TrendingCacheOptions { Freshness = TimeSpan.FromMinutes(5) },
            new FakeClock(DateTimeOffset.UtcNow)
        );

        var result = await sut.GetAsync(new TrendingQuery(24, 25));

        Assert.True(result.Adds.IsUnavailable);
        Assert.True(result.Drops.IsUnavailable);
        Assert.Contains("unavailable", result.Adds.Message!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task GetAsync_does_not_reuse_cache_between_lookback_and_limit_keys()
    {
        var source = new FakeSource { Values = [new TrendingSignalEntry("known", 8)] };
        var sut = new TrendingPlayersService(
            source,
            new FakeCatalog("known"),
            new TrendingCacheOptions { Freshness = TimeSpan.FromMinutes(5) },
            new FakeClock(DateTimeOffset.UtcNow)
        );

        await sut.GetAsync(new TrendingQuery(24, 25));
        await sut.GetAsync(new TrendingQuery(168, 10));

        Assert.Equal(
            [("add", 24, 25), ("drop", 24, 25), ("add", 168, 10), ("drop", 168, 10)],
            source.Calls
        );
    }

    private sealed class FakeSource : ITrendingSignalSource
    {
        public IReadOnlyList<TrendingSignalEntry> Values { get; init; } = [];
        public bool ThrowOnCall { get; set; }
        public bool ThrowTimeout { get; set; }
        public List<(string Type, int Hours, int Limit)> Calls { get; } = [];

        public Task<IReadOnlyList<TrendingSignalEntry>> GetAsync(
            string activityType,
            int lookbackHours,
            int limit,
            CancellationToken ct = default
        )
        {
            Calls.Add((activityType, lookbackHours, limit));
            if (ThrowTimeout)
                throw new TaskCanceledException("upstream timeout");
            if (ThrowOnCall)
                throw new HttpRequestException("upstream unavailable");
            return Task.FromResult(Values);
        }
    }

    private sealed class FakeCatalog(params string[] ids) : IPlayersCatalog
    {
        private readonly PlayersSnapshot _snapshot = new(
            ids.ToDictionary(id => id, id => new PlayerDetail(id, $"Player {id}", "RB", "KC"))
        );

        public Task<PlayersSnapshot> GetSnapshotAsync(CancellationToken ct = default) =>
            Task.FromResult(_snapshot);

        public Task<PlayerDetail?> GetPlayerAsync(
            string playerId,
            CancellationToken ct = default
        ) => Task.FromResult(_snapshot.TryGetDetail(playerId, out var player) ? player : null);

        public Task WarmAsync(CancellationToken ct = default) => Task.CompletedTask;

        public Task<PlayersCatalogStatus> GetStatusAsync(CancellationToken ct = default) =>
            Task.FromResult(new PlayersCatalogStatus(null, null, _snapshot.Count));

        public Task<IReadOnlyList<PlayerLite>> SearchByNameAsync(
            string query,
            int limit = 10,
            CancellationToken ct = default
        ) => Task.FromResult<IReadOnlyList<PlayerLite>>([]);
    }

    private sealed class FakeClock(DateTimeOffset now) : ITrendingClock
    {
        public DateTimeOffset Now { get; set; } = now;
    }
}
