namespace FantasyFootball.Application.Dtos;

public sealed record WaiverEntryDto(
    PlayerDto Player,
    string Status, // "claimed" | "pending"
    string? AddedByTeamId, // e.g., "r2"
    string? AddedByTeamName, // e.g., "FlyntCoal"
    string? AddedByOwnerId, // e.g., "411924353316298752" (Sleeper user ID)
    string? AddedByOwnerName,
    decimal? BidAmount
);
