namespace FantasyFootball.Application.Dtos;

public sealed record WaiverEntryDto(
    PlayerDto? PlayerAdded,
    PlayerDto? PlayerDropped,
    string Status, // "claimed" | "pending"
    string? AddedByTeamId, // e.g., "r2"
    string? AddedByTeamName, // e.g., "Example Team"
    string? AddedByOwnerId, // e.g., "1000000000000000901" (Sleeper user ID)
    string? AddedByOwnerName, // e.g. "ExampleOwner"
    decimal? BidAmount
);
