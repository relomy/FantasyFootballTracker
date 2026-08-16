namespace FantasyFootball.Application.Dtos;

/// <summary>
/// A league's rosters. <paramref name="UnmappedRemainder"/> is the count of provider player
/// references that could not be resolved to a canonical id and were therefore dropped from
/// <paramref name="Teams"/> (the "unmapped remainder"). A non-zero value means roster membership is
/// incomplete for this league — a queried player might be one of the dropped references — so ownership
/// must not assert "not owned" from an absence alone. Providers with no such gap report 0.
/// </summary>
public sealed record RosterDto(
    string LeagueId,
    IReadOnlyList<TeamWithPlayersDto> Teams,
    int UnmappedRemainder = 0
);

public sealed record TeamWithPlayersDto(TeamDto Team, IReadOnlyList<PlayerDto> Players);
