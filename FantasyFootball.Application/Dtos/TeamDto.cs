namespace FantasyFootball.Application.Dtos;

public sealed record TeamDto(
    string TeamId,
    string Name,
    string Owner
);