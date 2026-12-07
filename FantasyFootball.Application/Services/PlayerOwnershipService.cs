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

        var (fullName, player) = Describe(await _catalog.GetSnapshotAsync(ct), playerId);

        var rosterSnapshot = await _snapshots.CaptureAsync([player], ct);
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

            entries.Add(Project(league, availability, playerId, me));
        }

        return new PlayerOwnershipDto(playerId, fullName, entries);
    }

    // The catalog's name for nicer output, and the position No roster slot is judged on.
    private static (string FullName, PlayerPosition Player) Describe(
        PlayersSnapshot catalog,
        string playerId
    ) =>
        catalog.TryGet(playerId, out var p)
            ? (p.FullName, new PlayerPosition(playerId, p.Position))
            : (playerId, new PlayerPosition(playerId, PlayerPosition.Unknown));

    // One detail entry per verdict, sent as leagueAvailability. Only Owned names a team; every
    // other verdict is a teamless entry, and Unknown is never a trustworthy "not owned"
    // (docs/adr/0004).
    private static PlayerOwnershipEntryDto Project(
        LeagueRosterSnapshotLeague league,
        LeagueAvailability availability,
        string playerId,
        MyIdentity me
    ) =>
        availability is LeagueAvailability.Owned { Team: var owner }
            ? ProjectOwned(league, owner, playerId, me)
            : TeamlessEntry(league, TeamlessVerdict(availability));

    private static PlayerOwnershipEntryDto ProjectOwned(
        LeagueRosterSnapshotLeague league,
        TeamWithPlayersDto owner,
        string playerId,
        MyIdentity me
    )
    {
        var team = owner.Team;
        return new PlayerOwnershipEntryDto(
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
            Slot =
                owner.Players.FirstOrDefault(p => p.PlayerId == playerId)?.Slot
                ?? RosterSlot.Unknown,
        };
    }

    // On waivers carries its clear time when known; Unknown carries its reason.
    private static LeagueAvailabilityDto TeamlessVerdict(LeagueAvailability availability) =>
        availability switch
        {
            LeagueAvailability.FreeAgent => LeagueAvailabilityDto.FreeAgent,
            LeagueAvailability.OnWaivers { ClearsAt: var clearsAt } =>
                LeagueAvailabilityDto.OnWaivers(clearsAt),
            LeagueAvailability.Unknown { Reason: var reason } => LeagueAvailabilityDto.Unknown(
                reason
            ),
            LeagueAvailability.NoRosterSlot => LeagueAvailabilityDto.NoRosterSlot,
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
