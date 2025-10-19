namespace FantasyFootball.Application.Dtos;

public sealed record WaiverEntryDto(
    PlayerDto? PlayerAdded,
    PlayerDto? PlayerDropped,
    string Status, // "claimed" | "pending"
    string? AddedByTeamId, // e.g., "r2"
    string? AddedByTeamName, // e.g., "First All Team-IR"
    string? AddedByOwnerId, // e.g., "411924353316298752" (Sleeper user ID)
    string? AddedByOwnerName, // e.g. "FlyntCoal"
    decimal? BidAmount
);
