namespace FantasyFootball.Application.Dtos;

public sealed record WaiverEntryDto(
    PlayerDto Player,
    string Status, // "available" | "claimed"
    string? AddedByTeamId, // null if available
    string? AddedByTeamName, // null if available
    decimal? BidAmount // null if available / FCFS
);
