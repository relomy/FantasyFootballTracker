namespace FantasyFootball.Application.Dtos;

/// <summary>
/// A configured league exposed to the frontend so it never hand-types provider/league ids.
/// Enriched with display info (<see cref="Name"/>, <see cref="Season"/>) from the provider's
/// <c>GetLeague</c> lookup. When that lookup fails the league still appears, degraded:
/// <see cref="Name"/> falls back to the id and <see cref="Season"/> is null.
/// </summary>
public sealed record ConfiguredLeagueDto(
    string Provider,
    string LeagueId,
    string Name,
    int? Season
);
