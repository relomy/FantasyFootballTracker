namespace FantasyFootball.Application.Abstractions;

using FantasyFootball.Application.Dtos;

public interface IFantasyProvider
{
    Task<LeagueDto?> GetLeagueAsync(string leagueId, CancellationToken ct = default);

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
}
