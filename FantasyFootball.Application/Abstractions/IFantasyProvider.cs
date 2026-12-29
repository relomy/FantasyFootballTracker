namespace FantasyFootball.Application.Abstractions;

using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Players;

public interface IFantasyProvider
{
    Task<LeagueDto?> GetLeagueAsync(string leagueId, CancellationToken ct = default);

    /// <summary>
    /// This week's NFL opponents and their ranks by position. Throws when they could not be read.
    /// <see cref="DefenseRanks.NotOffered"/> when the provider has none.
    /// </summary>
    Task<DefenseRanks> GetDefenseRanksAsync(string leagueId, CancellationToken ct = default);

    /// <summary>
    /// Loads a league's rosters. Throws (typically <c>ProviderUnavailableException</c>) when they
    /// could not be loaded; never returns an empty roster to signal failure (docs/adr/0004).
    /// </summary>
    Task<RosterDto> GetRostersAsync(string leagueId, CancellationToken ct = default);

    /// <summary>
    /// The <see cref="Ownership.LineupPositions.Decided"/> positions the league's starting lineup
    /// can use, the input to No roster slot (GLOSSARY). Null when unknown: the league sent no
    /// lineup, or a slot's eligibility is not known. Read on the ownership path only, after
    /// <see cref="GetRostersAsync"/>, so a provider answers from league data it already holds where
    /// it can. Throws like any other read when the data could not be loaded.
    /// </summary>
    Task<IReadOnlySet<string>?> GetLineupPositionsAsync(
        string leagueId,
        CancellationToken ct = default
    );

    Task<IReadOnlyList<WaiverEntryDto>> GetWaiversAsync(
        string leagueId,
        int? week = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// The league's Recent activity: one entry per complete or pending transaction from the
    /// current NFL week and the <paramref name="weeks"/> - 1 before it, newest first. Failed and
    /// cancelled transactions are left out. Throws (<c>ProviderUnavailableException</c> or a read
    /// failure) when the activity could not be read; never returns an empty feed to signal failure
    /// (docs/adr/0004).
    /// </summary>
    Task<IReadOnlyList<ActivityEntryDto>> GetActivityAsync(
        string leagueId,
        int weeks = 2,
        CancellationToken ct = default
    );

    /// <summary>
    /// The pairing of <paramref name="teamId"/> (a <c>TeamDto.TeamId</c> of this league) for the
    /// provider's current matchup week, with the opponent's starters. Returns
    /// <see cref="MatchupDto.None"/> when there is no pairing (no schedule yet, a bye, an unknown
    /// team). Throws when the schedule could not be read; never returns None to signal failure
    /// (docs/adr/0004).
    /// </summary>
    Task<MatchupDto> GetMatchupAsync(
        string leagueId,
        string teamId,
        CancellationToken ct = default
    );

    /// <summary>
    /// The league's playoff bracket. A null bracket means the playoffs have not started, or the
    /// provider shows none. Throws when the playoffs could not be read; never returns a null or
    /// empty bracket to signal failure (docs/adr/0004).
    /// </summary>
    Task<PlayoffsDto> GetPlayoffsAsync(string leagueId, CancellationToken ct = default);
}
