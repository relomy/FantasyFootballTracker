using System.Globalization;
using FantasyFootball.Infrastructure.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FantasyFootball.Infrastructure.Providers.Espn;

/// <summary>
/// One ESPN league's free agents and players on waivers, by canonical player id: the waiver status
/// and game lock source. The whole set is read in one status-filtered call per league (paged) and
/// each entry goes through the ESPN player mapper, so a player Sleeper gives no ESPN id still maps
/// by name. A read is reused for <see cref="EspnPlayerPoolCache.PoolFor"/>. A failed read degrades
/// to no answer (and is remembered briefly); cancellation propagates.
/// </summary>
public sealed class EspnPlayerPool(
    IEspnClient client,
    IOptions<EspnOptions> options,
    IEspnPlayerMapper mapper,
    EspnPlayerPoolCache cache,
    ILogger<EspnPlayerPool> logger
)
{
    private readonly int _season = options.Value.Season;

    /// <summary>
    /// Entries keyed by canonical player id. A player who is not a free agent or on waivers in the
    /// league, one no entry maps to, one two entries map to, or any player when the read failed,
    /// is absent.
    /// </summary>
    public async Task<IReadOnlyDictionary<string, EspnPoolPlayer>> GetAsync(
        string leagueId,
        IReadOnlyCollection<string> playerIds,
        CancellationToken ct
    )
    {
        if (playerIds.Count == 0)
            return EspnPlayerPoolCache.EmptyPool;
        var pool = await PoolOfAsync(leagueId, ct).ConfigureAwait(false);
        var found = new Dictionary<string, EspnPoolPlayer>(StringComparer.Ordinal);
        foreach (var playerId in playerIds)
        {
            if (pool.TryGetValue(playerId, out var entry))
                found[playerId] = entry;
        }
        return found;
    }

    // One read per league at a time: a batch that waited reuses what the last read stored.
    private async Task<IReadOnlyDictionary<string, EspnPoolPlayer>> PoolOfAsync(
        string leagueId,
        CancellationToken ct
    )
    {
        var league = $"{_season}:{leagueId}";
        if (cache.TryGet(league, out var pool) || cache.IsFailing(league))
            return pool;

        var gate = cache.ReadGate(league);
        await gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (cache.TryGet(league, out pool) || cache.IsFailing(league))
                return pool;
            if (await ReadAsync(leagueId, ct).ConfigureAwait(false) is not { } read)
            {
                cache.MarkFailed(league);
                return EspnPlayerPoolCache.EmptyPool;
            }
            cache.Store(league, read);
            return read;
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task<IReadOnlyDictionary<string, EspnPoolPlayer>?> ReadAsync(
        string leagueId,
        CancellationToken ct
    )
    {
        try
        {
            var entries = await client
                .GetFreeAgentsAndWaiversAsync(_season, leagueId, ct)
                .ConfigureAwait(false);
            return await MapAsync(leagueId, entries, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // A 401 (missing or expired cookies) lands here too: Unknown, never Free agent.
            logger.LogWarning(ex, "ESPN player pool read failed for {LeagueId}", leagueId);
            return null;
        }
    }

    // Read-only and quiet: the mapper learns nothing and logs each entry at Debug; one summary
    // line per read. A player two entries map to is dropped: one of the two maps is wrong, and
    // either status could be the wrong one.
    private async Task<Dictionary<string, EspnPoolPlayer>> MapAsync(
        string leagueId,
        IReadOnlyList<EspnPoolPlayer> entries,
        CancellationToken ct
    )
    {
        var byPlayer = new Dictionary<string, EspnPoolPlayer>(StringComparer.Ordinal);
        var claimedTwice = new HashSet<string>(StringComparer.Ordinal);
        var outcomes = new Dictionary<EspnMappingOutcome, int>();
        foreach (var entry in entries)
        {
            var mapping = await mapper
                .Map(ReferenceOf(entry), EspnMappingMode.Lookup, ct)
                .ConfigureAwait(false);
            outcomes[mapping.Outcome] = outcomes.GetValueOrDefault(mapping.Outcome) + 1;
            if (mapping.Player is { } player && !byPlayer.TryAdd(player.PlayerId, entry))
                claimedTwice.Add(player.PlayerId);
        }
        foreach (var playerId in claimedTwice)
            byPlayer.Remove(playerId);

        logger.LogInformation(
            "ESPN league {LeagueId} free agents and waivers, {Entries} entries: {ById} mapped by id, "
                + "{ByName} by name, {Unmapped} unmapped, {ClaimedTwice} player claimed twice",
            leagueId,
            entries.Count,
            outcomes.GetValueOrDefault(EspnMappingOutcome.CrosswalkHit),
            outcomes.GetValueOrDefault(EspnMappingOutcome.FallbackHit),
            entries.Count
                - outcomes.GetValueOrDefault(EspnMappingOutcome.CrosswalkHit)
                - outcomes.GetValueOrDefault(EspnMappingOutcome.FallbackHit),
            claimedTwice.Count
        );
        return byPlayer;
    }

    private static EspnPlayerRef ReferenceOf(EspnPoolPlayer entry) =>
        new(
            entry.Id.ToString(CultureInfo.InvariantCulture),
            entry.Player?.FullName,
            entry.Player is { } p ? EspnApiClient.MapEspnPosition(p.DefaultPositionId) : null,
            entry.Player is { } t ? EspnApiClient.MapEspnProTeam(t.ProTeamId) : null
        );
}
