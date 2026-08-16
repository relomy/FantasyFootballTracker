using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FantasyFootball.Application.Services;

using FantasyFootball.Application.Abstractions;
using FantasyFootball.Application.Configuration;
using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Players;

/// <summary>
/// Aggregates per-league ownership for a given player across configured providers/leagues.
///
/// This is the single decision seam for "is this team mine?" (see docs/adr/0003): providers only
/// surface each team's owner identity tokens; the match against the caller's configured/derived
/// identity happens here and nowhere else.
/// </summary>
public sealed class PlayerOwnershipService(
    IProviderResolver resolver,
    IPlayersCatalog catalog,
    IOptions<LeaguesOptions> leagues,
    IMyTeamIdentity identity,
    ILogger<PlayerOwnershipService> logger
) : IPlayerOwnershipService
{
    private readonly IProviderResolver _resolver = resolver;
    private readonly IPlayersCatalog _catalog = catalog;
    private readonly LeaguesOptions _leagues = leagues.Value;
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

        var entries = new List<PlayerOwnershipEntryDto>();

        foreach (var kvp in _leagues)
        {
            var providerName = kvp.Key.Trim();
            var provider = _resolver.Resolve(providerName);
            if (provider is null)
            {
                continue; // unknown provider in config, safely skip
            }

            // The caller's own identity token for this provider (null when none configured/derived).
            var myToken = _identity.GetIdentityToken(providerName);

            foreach (var leagueId in kvp.Value.Distinct(StringComparer.Ordinal))
            {
                // Fetch roster set and see if any team contains the player
                // Get friendly league name from the provider (fallback to ID)
                var league = await provider.GetLeagueAsync(leagueId, ct);
                var leagueName =
                    league?.Name ?? kvp.Value.FirstOrDefault(l => l == leagueId) ?? leagueId;

                var roster = await provider.GetRostersAsync(leagueId, ct);

                // A configured identity that matches no team in this league is a normal neutral
                // outcome (a typo or a stale handle), logged for diagnosis — never an error.
                if (
                    myToken is not null
                    && !roster.Teams.Any(t => Contains(t.Team.OwnerIdentityTokens, myToken))
                )
                {
                    _logger.LogInformation(
                        "Configured {Provider} identity did not match any team in league {LeagueId}; ownership reads neutrally.",
                        providerName,
                        leagueId
                    );
                }

                var owningTeam = roster.Teams.FirstOrDefault(t =>
                    t.Players.Any(p =>
                        string.Equals(p.PlayerId, playerId, StringComparison.Ordinal)
                    )
                );

                if (owningTeam is null)
                {
                    // Not found on any team. Only a trustworthy "not owned" when the league mapped
                    // cleanly; if references were dropped (unmapped remainder), the player could be
                    // among them, so flag the result as incomplete rather than asserting not-owned.
                    entries.Add(
                        new PlayerOwnershipEntryDto(
                            Provider: providerName,
                            LeagueId: leagueId,
                            LeagueName: leagueName,
                            TeamId: null,
                            TeamName: null,
                            OwnerName: null,
                            DataIncomplete: roster.UnmappedRemainder > 0
                        )
                    );
                }
                else
                {
                    var tokens = owningTeam.Team.OwnerIdentityTokens;
                    var ownedByMe = myToken is not null && Contains(tokens, myToken);

                    entries.Add(
                        new PlayerOwnershipEntryDto(
                            Provider: providerName,
                            LeagueId: leagueId,
                            LeagueName: leagueName,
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
            }
        }

        return new PlayerOwnershipDto(playerId, fullName, entries);
    }

    // Token containment is case-insensitive: forgiving of ESPN SWID casing and a mistyped Sleeper
    // handle. Pathological id/handle collisions are astronomically unlikely (see docs/adr/0003).
    private static bool Contains(IReadOnlyList<string> tokens, string token) =>
        tokens.Any(t => string.Equals(t, token, StringComparison.OrdinalIgnoreCase));
}
