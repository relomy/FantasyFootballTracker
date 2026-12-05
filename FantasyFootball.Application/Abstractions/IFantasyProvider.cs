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
    Task<IReadOnlyList<WaiverEntryDto>> GetWaiversAsync(
        string leagueId,
        int? week = null,
        CancellationToken ct = default
    );
}
