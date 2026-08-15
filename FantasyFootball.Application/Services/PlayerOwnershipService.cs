using Microsoft.Extensions.Options;

namespace FantasyFootball.Application.Services;

using FantasyFootball.Application.Abstractions;
using FantasyFootball.Application.Configuration;
using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Players;

/// <summary>
/// Aggregates per-league ownership for a given player across configured providers/leagues.
/// </summary>
public sealed class PlayerOwnershipService(
    IProviderResolver resolver,
    IPlayersCatalog catalog,
    IOptions<LeaguesOptions> leagues
) : IPlayerOwnershipService
{
    private readonly IProviderResolver _resolver = resolver;
    private readonly IPlayersCatalog _catalog = catalog;
    private readonly LeaguesOptions _leagues = leagues.Value;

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

            foreach (var leagueId in kvp.Value.Distinct(StringComparer.Ordinal))
            {
                // Fetch roster set and see if any team contains the player
                // Get friendly league name from the provider (fallback to ID)
                var league = await provider.GetLeagueAsync(leagueId, ct);
                var leagueName =
                    league?.Name ?? kvp.Value.FirstOrDefault(l => l == leagueId) ?? leagueId;

                var roster = await provider.GetRostersAsync(leagueId, ct);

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
                    entries.Add(
                        new PlayerOwnershipEntryDto(
                            Provider: providerName,
                            LeagueId: leagueId,
                            LeagueName: leagueName,
                            TeamId: owningTeam.Team.TeamId,
                            TeamName: owningTeam.Team.Name,
                            OwnerName: owningTeam.Team.Owner
                        )
                    );
                }
            }
        }

        return new PlayerOwnershipDto(playerId, fullName, entries);
    }
}
