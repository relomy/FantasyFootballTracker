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
        var known = snapshot.TryGet(playerId, out var p);
        var fullName = known ? p.FullName : playerId;

        var rosterSnapshot = await _snapshots.CaptureAsync(
            [new PlayerPosition(playerId, known ? p.Position : "UNK")],
            ct
        );
        var entries = new List<PlayerOwnershipEntryDto>();

        foreach (var league in rosterSnapshot.Leagues)
        {
            // Resolved once per league, then judged synchronously across its teams.
            var me = await _matcher.ForAsync(league.Provider, ct);
            var availability = league.AvailabilityOf(playerId);

            // An Unavailable league loaded no teams to judge identity against.
            if (
                availability
                is not LeagueAvailability.Unknown
                {
                    Reason: LeagueAvailability.UnknownReason.UnavailableLeague
                }
            )
                LogIdentityMismatch(league, me);

            entries.Add(Project(league, availability, me));
        }

        return new PlayerOwnershipDto(playerId, fullName, entries);
    }

    // One detail entry per verdict, sent as leagueAvailability. Only Owned names a team; On waivers
    // carries its clear time when known; Unknown carries its reason and is never a trustworthy "not owned" (docs/adr/0004).
    private static PlayerOwnershipEntryDto Project(
        LeagueRosterSnapshotLeague league,
        LeagueAvailability availability,
        MyIdentity me
    ) =>
        availability switch
        {
            LeagueAvailability.Owned { Team.Team: var team } => new PlayerOwnershipEntryDto(
                Provider: league.Provider,
                LeagueId: league.LeagueId,
                LeagueName: league.LeagueName,
                TeamId: team.TeamId,
                TeamName: team.Name,
                OwnerName: team.Owner,
                LeagueAvailability: LeagueAvailabilityDto.Owned
            )
            {
                OwnedByMe = me.Owns(team),
                OwnerIdentityTokens = team.OwnerIdentityTokens,
            },
            LeagueAvailability.FreeAgent => TeamlessEntry(league, LeagueAvailabilityDto.FreeAgent),
            LeagueAvailability.OnWaivers { ClearsAt: var clearsAt } => TeamlessEntry(
                league,
                LeagueAvailabilityDto.OnWaivers(clearsAt)
            ),
            LeagueAvailability.Unknown { Reason: var reason } => TeamlessEntry(
                league,
                LeagueAvailabilityDto.Unknown(reason)
            ),
            LeagueAvailability.NoRosterSlot => TeamlessEntry(
                league,
                LeagueAvailabilityDto.NoRosterSlot
            ),
            // A new verdict must be projected on purpose, never skipped silently.
            _ => throw new System.Diagnostics.UnreachableException(),
        };

    // A configured identity that matches no team in this league is a normal neutral outcome (a
    // typo or a stale handle), logged for diagnosis — never an error.
    private void LogIdentityMismatch(LeagueRosterSnapshotLeague league, MyIdentity me)
    {
        if (!me.IsConfigured || league.Teams.Any(t => me.Owns(t.Team)))
            return;

        _logger.LogInformation(
            "Configured {Provider} identity did not match any team in league {LeagueId}; ownership reads neutrally.",
            league.Provider,
            league.LeagueId
        );
    }

    // An entry naming no owning team: every verdict but Owned.
    private static PlayerOwnershipEntryDto TeamlessEntry(
        LeagueRosterSnapshotLeague league,
        LeagueAvailabilityDto availability
    ) =>
        new(
            Provider: league.Provider,
            LeagueId: league.LeagueId,
            LeagueName: league.LeagueName,
            TeamId: null,
            TeamName: null,
            OwnerName: null,
            LeagueAvailability: availability
        );
}
