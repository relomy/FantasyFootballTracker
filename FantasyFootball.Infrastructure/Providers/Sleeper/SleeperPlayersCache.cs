namespace FantasyFootball.Infrastructure.Providers.Sleeper;

using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

/// <summary>
/// Caches Sleeper NFL players dictionary with ETag. Refreshes if stale or ETag changes.
/// </summary>
public sealed class SleeperPlayersCache
{
    private const string CacheKey = "SleeperPlayers:NFL";
    private const string ETagKey = "SleeperPlayers:NFL:ETag";

    // TTL can be generous because ETag protects against stale data.
    private static readonly TimeSpan EntryTtl = TimeSpan.FromMinutes(30);
    private readonly IMemoryCache _cache;
    private readonly SleeperApiClient _api;

    public SleeperPlayersCache(
        IMemoryCache cache,
        SleeperApiClient api,
        ILogger<SleeperPlayersCache> log
    )
    {
        _cache = cache;
        _api = api;
        _ = log; // discard for now
    }

    internal async Task<Dictionary<string, SleeperPlayer>> GetAsync(CancellationToken ct)
    {
        // Try from cache
        if (
            _cache.TryGetValue<Dictionary<string, SleeperPlayer>>(CacheKey, out var players)
            && _cache.TryGetValue<string>(ETagKey, out var etag)
        )
        {
            // Conditional GET with ETag
            var (fresh, newTag) = await _api.GetPlayersNflAsync(etag, ct);

            if (fresh is null)
            {
                // Not modified – keep current
                return players!;
            }

            // Updated – store and return
            Set(fresh, newTag);
            return fresh;
        }

        // Cold start – fetch without ETag
        var (initial, e) = await _api.GetPlayersNflAsync(previousEtag: null, ct);
        var dict = initial ?? new Dictionary<string, SleeperPlayer>();
        Set(dict, e);
        return dict;
    }

    private void Set(Dictionary<string, SleeperPlayer> players, string? etag)
    {
        _cache.Set(CacheKey, players, EntryTtl);
        if (!string.IsNullOrWhiteSpace(etag))
        {
            _cache.Set(ETagKey, etag, EntryTtl);
        }
    }
}
