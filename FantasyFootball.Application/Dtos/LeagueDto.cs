namespace FantasyFootball.Application.Dtos;

/// <summary>Minimal summary for a fantasy league.</summary>
public sealed record LeagueDto(
    string LeagueId,
    string Name,
    int Season,
    string Platform, // e.g., "sleeper"
    string Sport     // e.g., "nfl"
);