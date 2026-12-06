using FantasyFootball.Application.Ownership;

namespace FantasyFootball.Infrastructure.Providers.Espn;

/// <summary>
/// ESPN's own waiver status for players absent from a league's complete roster: WAIVERS is On
/// waivers, clearing at <c>waiverProcessDate</c> (never recomputed from the league's acquisition
/// settings); FREEAGENT is Free agent. ONTEAM for a player our snapshot has on no roster, and any
/// player ESPN gave no entry for, get no answer, so they read Unknown (Waiver status unavailable).
/// </summary>
public sealed class EspnWaiverStatusLookup(EspnPlayerPool pool) : IProviderWaiverStatusLookup
{
    public string Provider => "espn";

    public async Task<IReadOnlyDictionary<string, WaiverStatus>> GetAsync(
        string leagueId,
        IReadOnlyCollection<string> playerIds,
        CancellationToken ct = default
    )
    {
        var entries = await pool.GetAsync(leagueId, playerIds, ct).ConfigureAwait(false);
        var statuses = new Dictionary<string, WaiverStatus>(StringComparer.Ordinal);
        foreach (var (playerId, entry) in entries)
        {
            if (StatusOf(entry) is { } status)
                statuses[playerId] = status;
        }
        return statuses;
    }

    private static WaiverStatus? StatusOf(EspnPoolPlayer entry) =>
        entry.Status switch
        {
            "WAIVERS" => new WaiverStatus.OnWaivers(
                entry.WaiverProcessDate is { } ms
                    ? DateTimeOffset.FromUnixTimeMilliseconds(ms)
                    : null
            ),
            "FREEAGENT" => new WaiverStatus.FreeAgent(),
            _ => null,
        };
}
