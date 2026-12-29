namespace FantasyFootball.Application.Dtos;

public sealed record PlayerDto(
    string PlayerId,
    string FullName,
    string Position, // e.g., "RB"
    string NflTeam // e.g., "SF"
)
{
    /// <summary>
    /// Injury status (GLOSSARY.md "Injury status"): known (a code, or null when healthy or not in the
    /// catalog) or unknown with a reason. Set by <see cref="Players.RosterInjuries"/> on the roster
    /// path, never by a provider; null on every path that does not check (not checked here).
    /// </summary>
    public Checked<string?, Players.InjuryReason>? InjuryStatus { get; init; }

    /// <summary>
    /// Whether the player's NFL team is on its bye week this week (GLOSSARY.md "Bye week"): known, or
    /// unknown with a reason. Set by <see cref="Players.RosterByeWeeks"/> on the roster path, never by
    /// a provider; null on every path that does not check (not checked here).
    /// </summary>
    public Checked<bool, Players.ByeReason>? ByeThisWeek { get; init; }

    /// <summary>
    /// This week's NFL opponent and its rank against the player's position (GLOSSARY.md "Defense
    /// rank"): known (null for a bye, no team or an unranked position) or unknown with a reason. Set
    /// by <see cref="Players.RosterDefenseRanks"/> on the roster and matchup paths; null where the
    /// provider offers no ranks and on every other path.
    /// </summary>
    public Checked<
        Players.OpponentDefense?,
        Players.DefenseRankReason
    >? OpponentDefense { get; init; }

    /// <summary>
    /// The player's lineup slot on a roster (GLOSSARY.md "Roster slot"). Set by the provider on the
    /// roster path; <see cref="RosterSlot.Unknown"/> everywhere else.
    /// </summary>
    public RosterSlot Slot { get; init; }
}
