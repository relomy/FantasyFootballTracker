using FantasyFootball.Application.Abstractions;
using FantasyFootball.Application.Dtos;

namespace FantasyFootball.Application.Ownership;

/// <summary>
/// The single "is this team mine?" decision (docs/adr/0005, decision 2 as amended). Providers only
/// surface each team's owner identity tokens; this module compares them with the caller's identity
/// for the provider. Both the ownership path and the roster path call it, so they cannot disagree.
/// </summary>
public sealed class OwnedByMeMatcher(IMyTeamIdentity identity)
{
    private readonly IMyTeamIdentity _identity = identity;

    /// <summary>Whether an identity is configured or derived for <paramref name="provider"/>.</summary>
    public async Task<bool> HasIdentityAsync(string provider, CancellationToken ct = default) =>
        await _identity.GetIdentityTokenAsync(provider, ct) is not null;

    /// <summary>
    /// True only when the caller's identity for <paramref name="provider"/> is one of the team's
    /// owner identity tokens. False is neutral: no identity configured reads the same as no match.
    /// </summary>
    public async Task<bool> IsOwnedByMeAsync(
        string provider,
        TeamDto team,
        CancellationToken ct = default
    ) => Matches(await _identity.GetIdentityTokenAsync(provider, ct), team);

    /// <summary>The roster with each team's owned-by-me flag set; everything else unchanged.</summary>
    public async Task<RosterDto> WithOwnedByMeAsync(
        string provider,
        RosterDto roster,
        CancellationToken ct = default
    )
    {
        var myToken = await _identity.GetIdentityTokenAsync(provider, ct);
        return roster with
        {
            Teams = roster
                .Teams.Select(t =>
                    t with
                    {
                        Team = t.Team with { OwnedByMe = Matches(myToken, t.Team) },
                    }
                )
                .ToList(),
        };
    }

    private static bool Matches(string? myToken, TeamDto team) =>
        myToken is not null
        && team.OwnerIdentityTokens.Any(t =>
            // Case-insensitive: forgiving of ESPN SWID casing and a mistyped Sleeper handle.
            string.Equals(t, myToken, StringComparison.OrdinalIgnoreCase)
        );
}
