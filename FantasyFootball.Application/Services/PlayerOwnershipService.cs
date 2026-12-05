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
            var availability = league.AvailabilityOf(playerId);

            // An Unavailable league loaded no teams to judge identity against.
            if (
                availability
                is not LeagueAvailability.Unknown
                {
                    Reason: LeagueAvailability.UnknownReason.UnavailableLeague
                }
            )
                LogIdentityMismatch(league);

            entries.Add(Project(league, availability));
        }

        return new PlayerOwnershipDto(playerId, fullName, entries);
    }

    // One detail entry per verdict. Only Owned names a team; the detail wire reports Unknown, for
    // either reason, as DataIncomplete, never as a trustworthy "not owned" (docs/adr/0004).
    private PlayerOwnershipEntryDto Project(
        LeagueRosterSnapshotLeague league,
        LeagueAvailability availability
    ) =>
        availability switch
        {
            LeagueAvailability.Owned owned => new PlayerOwnershipEntryDto(
                Provider: league.Provider,
                LeagueId: league.LeagueId,
                LeagueName: league.LeagueName,
                TeamId: owned.Team.Team.TeamId,
                TeamName: owned.Team.Team.Name,
                OwnerName: owned.Team.Team.Owner
            )
            {
                OwnedByMe = _matcher.IsOwnedByMe(league.Provider, owned.Team.Team),
                OwnerIdentityTokens = owned.Team.Team.OwnerIdentityTokens,
            },
            LeagueAvailability.Free => TeamlessEntry(league, dataIncomplete: false),
            LeagueAvailability.Unknown => TeamlessEntry(league, dataIncomplete: true),
            // A new verdict must be projected on purpose, never skipped silently.
            _ => throw new System.Diagnostics.UnreachableException(),
        };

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

    // An entry naming no owning team: Free, or Unknown when dataIncomplete.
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
