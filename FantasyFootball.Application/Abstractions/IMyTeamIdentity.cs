namespace FantasyFootball.Application.Abstractions;

/// <summary>
/// Resolves the caller's own owner identity token for a provider, when one is configured or can be
/// derived. This is the single place the Sleeper/ESPN asymmetry lives (see docs/adr/0005): Sleeper
/// identity is <b>configured</b> (<c>MyTeams.sleeper</c>, a handle resolved once to a
/// <c>user_id</c>, or a <c>user_id</c> used as-is); ESPN identity is <b>derived</b> from the
/// existing <c>Espn.Swid</c> credential.
///
/// The comparison against a team's owner identity tokens does <b>not</b> happen here — that decision
/// lives solely in <c>OwnedByMeMatcher</c>. This seam only supplies the caller's token.
/// </summary>
public interface IMyTeamIdentity
{
    /// <summary>
    /// The caller's configured/derived owner identity token for <paramref name="provider"/>, or
    /// <c>null</c> when no identity is available for that provider (unconfigured, or a handle lookup
    /// that failed and will be retried). A null result means ownership for that provider reads
    /// neutrally — it is never evidence that the caller owns no team.
    /// </summary>
    /// <param name="provider">Provider key, e.g. "sleeper" or "espn" (case-insensitive).</param>
    /// <param name="ct">Cancellation token for the identity lookup.</param>
    Task<string?> GetIdentityTokenAsync(string provider, CancellationToken ct = default);
}
