namespace FantasyFootball.Application.Ownership;

/// <summary>
/// Whether a player absent from a league's complete roster can be added now or only claimed.
/// </summary>
public abstract record WaiverStatus
{
    private WaiverStatus() { }

    /// <summary>The player can be added right now (GLOSSARY "Free agent").</summary>
    public sealed record FreeAgent : WaiverStatus;

    /// <summary>The player can only be claimed until <paramref name="ClearsAt"/>, when known.</summary>
    public sealed record OnWaivers(DateTimeOffset? ClearsAt) : WaiverStatus;
}

/// <summary>
/// The per-league waiver status lookup the League roster snapshot consults for players absent
/// from a complete roster. One call per league per capture. A player missing from the result,
/// or a thrown failure, reads as Unknown (Waiver status unavailable), never as Free agent.
/// </summary>
public interface IWaiverStatusLookup
{
    Task<IReadOnlyDictionary<string, WaiverStatus>> GetAsync(
        string provider,
        string leagueId,
        IReadOnlyCollection<string> playerIds,
        CancellationToken ct = default
    );
}

/// <summary>
/// One provider's waiver status lookup, chosen by <see cref="Provider"/> (case-insensitive).
/// Same contract as <see cref="IWaiverStatusLookup"/>: no answer for a player means Unknown.
/// </summary>
public interface IProviderWaiverStatusLookup
{
    string Provider { get; }

    Task<IReadOnlyDictionary<string, WaiverStatus>> GetAsync(
        string leagueId,
        IReadOnlyCollection<string> playerIds,
        CancellationToken ct = default
    );
}

/// <summary>
/// Hands each league to its provider's lookup. A provider without one keeps the
/// <see cref="FreeAgentWaiverStatusLookup"/> answer until it reports waiver status (#172).
/// </summary>
public sealed class WaiverStatusLookupByProvider(IEnumerable<IProviderWaiverStatusLookup> lookups)
    : IWaiverStatusLookup
{
    private readonly IReadOnlyList<IProviderWaiverStatusLookup> _lookups = lookups.ToList();
    private readonly FreeAgentWaiverStatusLookup _fallback = new();

    public Task<IReadOnlyDictionary<string, WaiverStatus>> GetAsync(
        string provider,
        string leagueId,
        IReadOnlyCollection<string> playerIds,
        CancellationToken ct = default
    ) =>
        _lookups.FirstOrDefault(l =>
            string.Equals(l.Provider, provider.Trim(), StringComparison.OrdinalIgnoreCase)
        )
            is { } lookup
            ? lookup.GetAsync(leagueId, playerIds, ct)
            : _fallback.GetAsync(provider, leagueId, playerIds, ct);
}

/// <summary>
/// The lookup for a provider that does not report waiver status yet: every player absent from a
/// complete roster is a Free agent, as before waiver status existed.
/// </summary>
public sealed class FreeAgentWaiverStatusLookup : IWaiverStatusLookup
{
    private static readonly WaiverStatus FreeAgent = new WaiverStatus.FreeAgent();

    public Task<IReadOnlyDictionary<string, WaiverStatus>> GetAsync(
        string provider,
        string leagueId,
        IReadOnlyCollection<string> playerIds,
        CancellationToken ct = default
    ) =>
        Task.FromResult<IReadOnlyDictionary<string, WaiverStatus>>(
            playerIds.Distinct(StringComparer.Ordinal).ToDictionary(id => id, _ => FreeAgent)
        );
}
