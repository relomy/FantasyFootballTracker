namespace FantasyFootball.Application.Abstractions;

using FantasyFootball.Application.Dtos;

public interface IFantasyProvider
{
    Task<LeagueDto?> GetLeagueAsync(string leagueId, CancellationToken ct = default);
    Task<RosterDto> GetRostersAsync(string leagueId, CancellationToken ct = default);
    Task<IReadOnlyList<WaiverEntryDto>> GetWaiversAsync(
        string leagueId,
        int? week = null,
        CancellationToken ct = default
    );
}
