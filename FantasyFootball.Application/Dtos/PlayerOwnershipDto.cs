namespace FantasyFootball.Application.Dtos;

/// <summary>
/// Aggregated ownership information for a single player across many leagues/providers.
/// </summary>
public sealed record PlayerOwnershipDto(
    string PlayerId,
    string FullName,
    IReadOnlyList<PlayerOwnershipEntryDto> Ownerships
);

/// <summary>
/// One league's ownership info (or free agent if team fields are null).
/// </summary>
public sealed record PlayerOwnershipEntryDto(
    string Provider, // "sleeper", "espn", ...
    string LeagueId,
    string? LeagueName, // optional: we try to fetch league name
    string? TeamId, // e.g., "r2" in Sleeper
    string? TeamName, // e.g., "Shadynasty's"
    string? OwnerName // user display name, when available
);
