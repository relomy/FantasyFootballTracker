namespace FantasyFootball.Application.Dtos;

public sealed record PlayerSuggestDto(
    string PlayerId,
    string FullName,
    string Position,
    string NflTeam
);
