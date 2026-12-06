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
/// The lookup until a provider reports waiver status: every player absent from a complete
/// roster is a Free agent, as before waiver status existed.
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
