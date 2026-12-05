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
/// Owned-by-me on each entry comes from <see cref="OwnedByMeMatcher"/>, the single "is this team
/// mine?" decision shared with the roster path (see docs/adr/0005).
/// </summary>
public sealed class PlayerOwnershipService(
    IPlayersCatalog catalog,
    ILeagueRosterSnapshots snapshots,
    OwnedByMeMatcher matcher,
    ILogger<PlayerOwnershipService> logger
) : IPlayerOwnershipService
{
    private readonly IPlayersCatalog _catalog = catalog;
    private readonly ILeagueRosterSnapshots _snapshots = snapshots;
    private readonly OwnedByMeMatcher _matcher = matcher;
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
            // An unavailable league (its roster fetch failed) has no teams to judge ownership or
            // identity against: report it as incomplete, never as a trustworthy "not owned".
            if (!league.DataAvailable)
            {
                entries.Add(TeamlessEntry(league, dataIncomplete: true));
                continue;
            }

            LogIdentityMismatch(league);

            if (!league.Owners.TryGetValue(playerId, out var owningTeam))
            {
                entries.Add(TeamlessEntry(league, dataIncomplete: !league.DataComplete));
                continue;
            }

            var tokens = owningTeam.Team.OwnerIdentityTokens;
            var ownedByMe = _matcher.IsOwnedByMe(league.Provider, owningTeam.Team);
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

    // A configured identity that matches no team in this league is a normal neutral outcome (a
    // typo or a stale handle), logged for diagnosis — never an error.
    private void LogIdentityMismatch(LeagueRosterSnapshotLeague league)
    {
        if (
            !_matcher.HasIdentity(league.Provider)
            || league.Teams.Any(t => _matcher.IsOwnedByMe(league.Provider, t.Team))
        )
            return;

        _logger.LogInformation(
            "Configured {Provider} identity did not match any team in league {LeagueId}; ownership reads neutrally.",
            league.Provider,
            league.LeagueId
        );
    }

    // An entry naming no owning team: "not owned" when the league is complete, otherwise unknown.
    private static PlayerOwnershipEntryDto TeamlessEntry(
        LeagueRosterSnapshotLeague league,
        bool dataIncomplete
    ) =>
        new(
            Provider: league.Provider,
            LeagueId: league.LeagueId,
            LeagueName: league.LeagueName,
            TeamId: null,
            TeamName: null,
            OwnerName: null,
            DataIncomplete: dataIncomplete
        );
}
