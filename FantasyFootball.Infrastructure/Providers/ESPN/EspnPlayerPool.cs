using System.Globalization;
using FantasyFootball.Application.Abstractions;
using FantasyFootball.Infrastructure.Configuration;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FantasyFootball.Infrastructure.Providers.Espn;

/// <summary>
/// One ESPN league's player pool entries for canonical players: the waiver status and game lock
/// source. Players go through the authoritative crosswalk; each entry is cached for
/// <see cref="CacheFor"/>, and the players not cached are asked for in one call per league.
/// A failed call degrades to no answer for those players; cancellation propagates.
/// </summary>
public sealed class EspnPlayerPool(
    IEspnClient client,
    IOptions<EspnOptions> options,
    IPlayerIdCrosswalk crosswalk,
    IMemoryCache cache,
    ILogger<EspnPlayerPool> logger
)
{
    public static readonly TimeSpan CacheFor = TimeSpan.FromMinutes(5);

    private readonly int _season = options.Value.Season;

    /// <summary>
    /// Entries keyed by canonical player id. A player with no ESPN id, one ESPN did not return, or
    /// one whose call failed is absent.
    /// </summary>
    public async Task<IReadOnlyDictionary<string, EspnPoolPlayer>> GetAsync(
        string leagueId,
        IReadOnlyCollection<string> playerIds,
        CancellationToken ct
    )
    {
        var found = new Dictionary<string, EspnPoolPlayer>(StringComparer.Ordinal);
        var missing = new Dictionary<long, List<string>>();
        foreach (var playerId in playerIds.Distinct(StringComparer.Ordinal))
        {
            if (EspnIdOf(playerId) is not { } espnId)
                continue;
            if (
                cache.TryGetValue(Key(leagueId, espnId), out EspnPoolPlayer? hit) && hit is not null
            )
                found[playerId] = hit;
            else if (missing.TryGetValue(espnId, out var sharing))
                sharing.Add(playerId);
            else
                missing[espnId] = [playerId];
        }

        if (missing.Count > 0)
        {
            foreach (var entry in await FetchAsync(leagueId, missing.Keys, ct))
            {
                if (!missing.TryGetValue(entry.Id, out var asked))
                    continue;
                cache.Set(Key(leagueId, entry.Id), entry, CacheFor);
                foreach (var playerId in asked)
                    found[playerId] = entry;
            }
        }
        return found;
    }

    private long? EspnIdOf(string playerId) =>
        long.TryParse(
            crosswalk.MapInternalToEspn(playerId),
            NumberStyles.AllowLeadingSign,
            CultureInfo.InvariantCulture,
            out var id
        )
            ? id
            : null;

    private async Task<IReadOnlyList<EspnPoolPlayer>> FetchAsync(
        string leagueId,
        IReadOnlyCollection<long> espnIds,
        CancellationToken ct
    )
    {
        try
        {
            return await client
                .GetPlayerPoolAsync(_season, leagueId, espnIds, ct)
                .ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // A 401 (missing or expired cookies) lands here too: Unknown, never Free agent.
            logger.LogWarning(ex, "ESPN player pool read failed for {LeagueId}", leagueId);
            return [];
        }
    }

    private (string, int, string, long) Key(string leagueId, long espnId) =>
        ("espn:pool", _season, leagueId, espnId);
}
