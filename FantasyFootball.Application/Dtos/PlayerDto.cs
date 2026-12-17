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
    /// Whether the player's NFL team is on its bye week this week (GLOSSARY.md "Bye week"): known, or
    /// unknown with a reason. Set by <see cref="Players.RosterByeWeeks"/> on the roster path, never by
    /// a provider; null on every path that does not check (not checked here).
    /// </summary>
    public Checked<bool, Players.ByeReason>? ByeThisWeek { get; init; }

    /// <summary>
    /// The player's lineup slot on a roster (GLOSSARY.md "Roster slot"). Set by the provider on the
    /// roster path; <see cref="RosterSlot.Unknown"/> everywhere else.
    /// </summary>
    public RosterSlot Slot { get; init; }
}
