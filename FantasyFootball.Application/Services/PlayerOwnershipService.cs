using Microsoft.Extensions.Options;

namespace FantasyFootball.Application.Services;

using FantasyFootball.Application.Abstractions;
using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Players;

/// <summary>
/// Options binding for "Leagues" section in configuration:
/// {
///   "Leagues": {
///     "sleeper": [ "1000000000000000902", "123..." ],
///     "espn":    [ "espn-league-1" ]
///   }
/// }
/// </summary>
public sealed class LeaguesOptions : Dictionary<string, List<string>> { }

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
                var roster = await provider.GetRostersAsync(leagueId, ct).ConfigureAwait(false);

                var owningTeam = roster.Teams.FirstOrDefault(t =>
                    t.Players.Any(p =>
                        string.Equals(p.PlayerId, playerId, StringComparison.Ordinal)
                    )
                );

                // Optionally fetch league metadata for nicer output (name)
                string? leagueName = null;
                try
                {
                    var league = await provider.GetLeagueAsync(leagueId, ct).ConfigureAwait(false);
                    leagueName = league?.Name;
                }
                catch
                {
                    // Non-fatal: keep going if a provider fails to return league metadata.
                }

                if (owningTeam is null)
                {
                    // Not owned in this league
                    entries.Add(
                        new PlayerOwnershipEntryDto(
                            Provider: providerName,
                            LeagueId: leagueId,
                            LeagueName: leagueName,
                            TeamId: null,
                            TeamName: null,
                            OwnerName: null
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
