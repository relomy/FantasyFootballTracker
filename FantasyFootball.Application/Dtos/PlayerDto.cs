namespace FantasyFootball.Application.Dtos;

public sealed record PlayerDto(
    string PlayerId,
    string FullName,
    string Position,   // e.g., "RB"
    string NflTeam     // e.g., "SF"
);