namespace FantasyFootball.Application.Ownership;

/// <summary>
/// Which player positions a league's starting lineup can use, the input to
/// <see cref="LeagueAvailability.NoRosterSlot"/>. Only <see cref="Decided"/> positions are ever
/// judged; any other position (IDP, punter, an unknown code) is never No roster slot.
/// </summary>
public static class LineupPositions
{
    /// <summary>The canonical (Sleeper catalog) positions whose slot eligibility is known.</summary>
    public static IReadOnlySet<string> Decided { get; } =
        new HashSet<string>(StringComparer.Ordinal) { "QB", "RB", "WR", "TE", "K", "DEF" };

    /// <summary>
    /// The decided positions that <paramref name="slots"/> can start, given each slot's eligible
    /// positions in <paramref name="eligibility"/> (an empty list for bench, IDP and other slots
    /// that start none of them). Null when a slot is missing from the table: an unknown slot might
    /// start any position, so the lineup is unknown rather than guessed. Null too when there are
    /// no slots at all: a lineup that starts nobody is missing data, not a league without slots.
    /// </summary>
    public static IReadOnlySet<string>? FromSlots<TSlot>(
        IEnumerable<TSlot> slots,
        IReadOnlyDictionary<TSlot, string[]> eligibility
    )
        where TSlot : notnull
    {
        var positions = new HashSet<string>(StringComparer.Ordinal);
        var any = false;
        foreach (var slot in slots)
        {
            if (!eligibility.TryGetValue(slot, out var eligible))
                return null;
            positions.UnionWith(eligible);
            any = true;
        }
        return any ? positions : null;
    }

    /// <summary>
    /// True when <paramref name="lineup"/> is known, <paramref name="position"/> is decided, and the
    /// lineup has no slot for it.
    /// </summary>
    public static bool HasNoSlotFor(IReadOnlySet<string>? lineup, string position) =>
        lineup is not null && Decided.Contains(position) && !lineup.Contains(position);
}
