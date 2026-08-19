using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FantasyFootball.Application.Services;

using FantasyFootball.Application.Abstractions;
using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Ownership;
using FantasyFootball.Application.Players;

/// <summary>
/// Aggregates per-league ownership for a given player across configured providers/leagues.
///
/// This is the single decision seam for "is this team mine?" (see docs/adr/0003): providers only
/// surface each team's owner identity tokens; the match against the caller's configured/derived
/// identity happens here and nowhere else.
/// </summary>
public sealed class PlayerOwnershipService(
    IPlayersCatalog catalog,
    ILeagueRosterSnapshots snapshots,
    IMyTeamIdentity identity,
    ILogger<PlayerOwnershipService> logger
) : IPlayerOwnershipService
{
    private readonly IPlayersCatalog _catalog = catalog;
    private readonly ILeagueRosterSnapshots _snapshots = snapshots;
    private readonly IMyTeamIdentity _identity = identity;
    private readonly ILogger<PlayerOwnershipService> _logger = logger;

    public async Task<PlayerOwnershipDto> GetOwnershipAsync(
        string playerId,
        CancellationToken ct = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(playerId);

        // fetch player full name for nicer output
        var snapshot = await _catalog.GetSnapshotAsync(ct);
        var fullName = snapshot.TryGet(playerId, out var p) ? p.FullName : playerId;

        var rosterSnapshot = await _snapshots.CaptureAsync(ct);
        var entries = new List<PlayerOwnershipEntryDto>();

        foreach (var league in rosterSnapshot.Leagues)
        {
            // The caller's own identity token for this provider (null when none configured/derived).
            var myToken = _identity.GetIdentityToken(league.Provider);

            // A configured identity that matches no team in this league is a normal neutral
            // outcome (a typo or a stale handle), logged for diagnosis — never an error.
            if (
                myToken is not null
                && !league.Teams.Any(t => Contains(t.Team.OwnerIdentityTokens, myToken))
            )
            {
                _logger.LogInformation(
                    "Configured {Provider} identity did not match any team in league {LeagueId}; ownership reads neutrally.",
                    league.Provider,
                    league.LeagueId
                );
            }

            if (!league.Owners.TryGetValue(playerId, out var owningTeam))
            {
                entries.Add(
                    new PlayerOwnershipEntryDto(
                        Provider: league.Provider,
                        LeagueId: league.LeagueId,
                        LeagueName: league.LeagueName,
                        TeamId: null,
                        TeamName: null,
                        OwnerName: null,
                        DataIncomplete: !league.DataComplete
                    )
                );
                continue;
            }

            var tokens = owningTeam.Team.OwnerIdentityTokens;
            var ownedByMe = myToken is not null && Contains(tokens, myToken);
            entries.Add(
                new PlayerOwnershipEntryDto(
                    Provider: league.Provider,
                    LeagueId: league.LeagueId,
                    LeagueName: league.LeagueName,
                    TeamId: owningTeam.Team.TeamId,
                    TeamName: owningTeam.Team.Name,
                    OwnerName: owningTeam.Team.Owner
                )
                {
                    OwnedByMe = ownedByMe,
                    OwnerIdentityTokens = tokens,
                }
            );
        }

        return new PlayerOwnershipDto(playerId, fullName, entries);
    }

    // Token containment is case-insensitive: forgiving of ESPN SWID casing and a mistyped Sleeper
    // handle. Pathological id/handle collisions are astronomically unlikely (see docs/adr/0003).
    private static bool Contains(IReadOnlyList<string> tokens, string token) =>
        tokens.Any(t => string.Equals(t, token, StringComparison.OrdinalIgnoreCase));
}
