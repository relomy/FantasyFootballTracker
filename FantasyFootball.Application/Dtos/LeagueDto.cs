namespace FantasyFootball.Application.Dtos;

/// <summary>Minimal summary for a fantasy league.</summary>
public sealed record LeagueDto(
    string LeagueId,
    string Name,
    int Season,
    string Platform, // e.g., "sleeper"
    string Sport // e.g., "nfl"
)
{
    /// <summary>
    /// The <see cref="Ownership.LineupPositions.Decided"/> positions the league's starting lineup
    /// can use, decoded by the provider from its lineup slots. Null when unknown: the settings
    /// were not loaded, or a slot's eligibility is not known (GLOSSARY "No roster slot").
    /// </summary>
    public IReadOnlySet<string>? LineupPositions { get; init; }
}
