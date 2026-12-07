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

    /// <summary>
    /// True when the player's NFL team is on its bye week this week (GLOSSARY.md "Bye week"), in the
    /// regular season only; false when not, or when the bye weeks are unknown. Set by
    /// <see cref="Players.RosterByeWeeks"/> on the roster path, never by a provider.
    /// </summary>
    public bool ByeThisWeek { get; init; }

    /// <summary>
    /// The player's lineup slot on a roster (GLOSSARY.md "Roster slot"). Set by the provider on the
    /// roster path; <see cref="RosterSlot.Unknown"/> everywhere else.
    /// </summary>
    public RosterSlot Slot { get; init; }
}
