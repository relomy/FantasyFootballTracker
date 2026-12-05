using FantasyFootball.Application.Abstractions;
using FantasyFootball.Application.Dtos;

namespace FantasyFootball.Application.Ownership;

/// <summary>
/// The single "is this team mine?" decision (docs/adr/0005, decision 2 as amended). Providers only
/// surface each team's owner identity tokens; this module compares them with the caller's identity
/// for the provider. Both the ownership path and the roster path go through it, so they cannot
/// disagree.
///
/// Resolving the identity can do I/O (a Sleeper handle lookup), so it is awaited once per request via
/// <see cref="ForAsync"/>; the returned <see cref="MyIdentity"/> then judges any number of teams
/// synchronously.
/// </summary>
public sealed class OwnedByMeMatcher(IMyTeamIdentity identity)
{
    private readonly IMyTeamIdentity _identity = identity;

    /// <summary>The caller's identity for <paramref name="provider"/>, resolved once.</summary>
    public async Task<MyIdentity> ForAsync(string provider, CancellationToken ct = default) =>
        new(await _identity.GetIdentityTokenAsync(provider, ct));
}

/// <summary>
/// The caller's resolved identity token for one provider. A null token (nothing configured, or a
/// lookup that failed) reads neutrally: it matches no team and is never evidence of non-ownership.
/// </summary>
public sealed record MyIdentity(string? Token)
{
    /// <summary>Whether an identity is configured or derived for the provider.</summary>
    public bool IsConfigured => Token is not null;

    /// <summary>True only when the identity is one of the team's owner identity tokens.</summary>
    public bool Owns(TeamDto team) =>
        Token is { } mine
        && team.OwnerIdentityTokens.Any(t =>
            // Case-insensitive: forgiving of ESPN SWID casing and a mistyped Sleeper handle.
            string.Equals(t, mine, StringComparison.OrdinalIgnoreCase)
        );

    /// <summary>The roster with each team's owned-by-me flag set; everything else unchanged.</summary>
    public RosterDto WithOwnedByMe(RosterDto roster) =>
        roster with
        {
            Teams = roster
                .Teams.Select(t => t with { Team = t.Team with { OwnedByMe = Owns(t.Team) } })
                .ToList(),
        };
}
