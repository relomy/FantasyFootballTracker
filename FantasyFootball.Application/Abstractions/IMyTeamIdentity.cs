namespace FantasyFootball.Application.Abstractions;

/// <summary>
/// Resolves the caller's own owner identity token for a provider, when one is configured or can be
/// derived. This is the single place the Sleeper/ESPN asymmetry lives (see docs/adr/0005): Sleeper
/// identity is <b>configured</b> (<c>MyTeams.sleeper</c>); ESPN identity is <b>derived</b> from the
/// existing <c>Espn.Swid</c> credential.
///
/// The comparison against a team's owner identity tokens does <b>not</b> happen here — that decision
/// lives solely in <c>OwnedByMeMatcher</c>. This seam only supplies the caller's token.
/// </summary>
public interface IMyTeamIdentity
{
    /// <summary>
    /// The caller's configured/derived owner identity token for <paramref name="provider"/>, or
    /// <c>null</c> when no identity is available for that provider. A null result means ownership for
    /// that provider reads neutrally — it is never evidence that the caller owns no team.
    /// </summary>
    /// <param name="provider">Provider key, e.g. "sleeper" or "espn" (case-insensitive).</param>
    string? GetIdentityToken(string provider);
}
