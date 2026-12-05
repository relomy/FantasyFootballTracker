namespace FantasyFootball.Application.Dtos;

public sealed record PlayerDto(
    string PlayerId,
    string FullName,
    string Position, // e.g., "RB"
    string NflTeam // e.g., "SF"
)
{
    /// <summary>
    /// Injury status code (GLOSSARY.md "Injury status"), or null when healthy or not in the
    /// catalog. Set by <see cref="Players.RosterInjuries"/> on the roster path, never by a provider.
    /// </summary>
    public string? InjuryStatus { get; init; }
}
