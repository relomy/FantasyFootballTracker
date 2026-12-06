using System.Globalization;
using FantasyFootball.Application.Abstractions;
using FantasyFootball.Infrastructure.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FantasyFootball.Infrastructure.Providers.Espn;

/// <summary>
/// One ESPN league's player pool entries for canonical players: the waiver status and game lock
/// source. Players go through the authoritative crosswalk. What <see cref="EspnPlayerPoolCache"/>
/// remembers is reused; the rest are asked for in one call per league. A failed call degrades to
/// no answer for those players (and is remembered briefly); cancellation propagates.
/// </summary>
public sealed class EspnPlayerPool(
    IEspnClient client,
    IOptions<EspnOptions> options,
    IPlayerIdCrosswalk crosswalk,
    EspnPlayerPoolCache cache,
    ILogger<EspnPlayerPool> logger
)
{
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
        var league = $"{_season}:{leagueId}";
        var byEspnId = new Dictionary<long, List<string>>();
        foreach (var playerId in playerIds.Distinct(StringComparer.Ordinal))
        {
            if (EspnIdOf(playerId) is not { } espnId)
                continue;
            if (!byEspnId.TryGetValue(espnId, out var sharing))
                byEspnId[espnId] = sharing = [];
            sharing.Add(playerId);
        }

        if (Unremembered(league, byEspnId.Keys).Count > 0 && !cache.IsFailing(league))
            await ReadMissingAsync(league, leagueId, byEspnId.Keys, ct).ConfigureAwait(false);

        var found = new Dictionary<string, EspnPoolPlayer>(StringComparer.Ordinal);
        foreach (var (espnId, asked) in byEspnId)
        {
            if (cache.TryGet(league, espnId, out var entry) && entry is not null)
                asked.ForEach(playerId => found[playerId] = entry);
        }
        return found;
    }

    // One read per league at a time: a batch that waited re-checks what the last read stored.
    private async Task ReadMissingAsync(
        string league,
        string leagueId,
        IReadOnlyCollection<long> espnIds,
        CancellationToken ct
    )
    {
        var gate = cache.ReadGate(league);
        await gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var missing = Unremembered(league, espnIds);
            if (missing.Count == 0 || cache.IsFailing(league))
                return;
            var entries = await FetchAsync(leagueId, missing, ct).ConfigureAwait(false);
            if (entries is null)
            {
                cache.MarkFailed(league);
                return;
            }
            var returned = entries.ToDictionary(e => e.Id);
            foreach (var espnId in missing)
                cache.Store(league, espnId, returned.GetValueOrDefault(espnId));
        }
        finally
        {
            gate.Release();
        }
    }

    private List<long> Unremembered(string league, IEnumerable<long> espnIds) =>
        espnIds.Where(id => !cache.TryGet(league, id, out _)).ToList();

    private long? EspnIdOf(string playerId) =>
        long.TryParse(
            crosswalk.MapInternalToEspn(playerId),
            NumberStyles.AllowLeadingSign,
            CultureInfo.InvariantCulture,
            out var id
        )
            ? id
            : null;

    private async Task<IReadOnlyList<EspnPoolPlayer>?> FetchAsync(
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
            return null;
        }
    }
}
