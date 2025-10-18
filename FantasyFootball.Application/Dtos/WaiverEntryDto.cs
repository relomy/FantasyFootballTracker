namespace FantasyFootball.Application.Dtos;

public sealed record WaiverEntryDto(
    PlayerDto Player,
    string Status, // "claimed" | "pending"
    string? AddedByTeamId, // e.g., "r2"
    string? AddedByTeamName, // e.g., "ExampleOwner"
    string? AddedByOwnerId, // e.g., "1000000000000000901" (Sleeper user ID)
    string? AddedByOwnerName,
    decimal? BidAmount
);
