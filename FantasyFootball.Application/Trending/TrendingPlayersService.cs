using FantasyFootball.Application.Players;

namespace FantasyFootball.Application.Trending;

public sealed class TrendingPlayersService : ITrendingPlayersService
{
    private const string Adds = "add";
    private const string Drops = "drop";
    private readonly ITrendingSignalSource _source;
    private readonly IPlayersCatalog _catalog;
    private readonly TrendingCacheOptions _options;
    private readonly ITrendingClock _clock;
    private readonly Dictionary<CacheKey, CacheEntry> _cache = [];
    private readonly object _cacheLock = new();

    public TrendingPlayersService(
        ITrendingSignalSource source,
        IPlayersCatalog catalog,
        TrendingCacheOptions options,
        ITrendingClock clock
    )
    {
        _source = source;
        _catalog = catalog;
        _options = options;
        _clock = clock;
    }

    public async Task<TrendingPlayersDto> GetAsync(
        TrendingQuery query,
        CancellationToken ct = default
    )
    {
        var normalized = TrendingQuery.Normalize(query);
        var snapshot = await TryGetSnapshotAsync(ct);
        var addsTask = GetSectionAsync(Adds, normalized, snapshot, ct);
        var dropsTask = GetSectionAsync(Drops, normalized, snapshot, ct);
        await Task.WhenAll(addsTask, dropsTask);

        // Both tasks have completed; awaiting them reads the results without blocking.
        return new TrendingPlayersDto(normalized, await addsTask, await dropsTask);
    }

    private async Task<TrendingSectionDto> GetSectionAsync(
        string activityType,
        TrendingQuery query,
        PlayersSnapshot? snapshot,
        CancellationToken ct
    )
    {
        var key = new CacheKey(activityType, query.LookbackHours, query.Limit);
        var now = _clock.Now;
        CacheEntry? cached;
        lock (_cacheLock)
        {
            _cache.TryGetValue(key, out cached);
        }

        if (cached is not null && now - cached.FetchedAtUtc <= _options.Freshness)
        {
            return Hydrate(
                activityType,
                query,
                cached.Values,
                cached.FetchedAtUtc,
                false,
                snapshot
            );
        }

        try
        {
            var values = await _source.GetAsync(activityType, query.LookbackHours, query.Limit, ct);
            cached = new CacheEntry(values, now);
            lock (_cacheLock)
            {
                _cache[key] = cached;
            }
            return Hydrate(activityType, query, values, now, false, snapshot);
        }
        catch (Exception ex)
            when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            if (cached is not null)
            {
                return Hydrate(
                    activityType,
                    query,
                    cached.Values,
                    cached.FetchedAtUtc,
                    true,
                    snapshot,
                    "Showing the last successful result; the Sleeper signal is stale."
                );
            }

            return new TrendingSectionDto(
                activityType,
                query.LookbackHours,
                query.Limit,
                [],
                null,
                false,
                true,
                false,
                0,
                "Trending activity is unavailable right now."
            );
        }
    }

    private async Task<PlayersSnapshot?> TryGetSnapshotAsync(CancellationToken ct)
    {
        try
        {
            return await _catalog.GetSnapshotAsync(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return null;
        }
    }

    private static TrendingSectionDto Hydrate(
        string activityType,
        TrendingQuery query,
        IReadOnlyList<TrendingSignalEntry> values,
        DateTimeOffset fetchedAtUtc,
        bool stale,
        PlayersSnapshot? snapshot,
        string? message = null
    )
    {
        if (snapshot is null)
        {
            return new TrendingSectionDto(
                activityType,
                query.LookbackHours,
                query.Limit,
                [],
                fetchedAtUtc,
                stale,
                true,
                false,
                values.Count,
                "Canonical player details are unavailable right now."
            );
        }

        var items = new List<TrendingPlayerDto>();
        var omitted = 0;
        foreach (var value in values.OrderByDescending(value => value.Count))
        {
            if (snapshot.TryGetDetail(value.PlayerId, out var player))
                items.Add(new TrendingPlayerDto(player, value.Count));
            else
                omitted++;
        }

        return new TrendingSectionDto(
            activityType,
            query.LookbackHours,
            query.Limit,
            items,
            fetchedAtUtc,
            stale,
            false,
            omitted > 0,
            omitted,
            message ?? (omitted > 0 ? "Some trending players could not be hydrated." : null)
        );
    }

    private readonly record struct CacheKey(string ActivityType, int LookbackHours, int Limit);

    private sealed record CacheEntry(
        IReadOnlyList<TrendingSignalEntry> Values,
        DateTimeOffset FetchedAtUtc
    );
}
