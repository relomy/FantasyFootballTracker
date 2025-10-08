namespace FantasyFootball.Application.Dtos;

public sealed record RosterDto(
    string LeagueId,
    IReadOnlyList<TeamWithPlayersDto> Teams
);

public sealed record TeamWithPlayersDto(
    TeamDto Team,
    IReadOnlyList<PlayerDto> Players
);