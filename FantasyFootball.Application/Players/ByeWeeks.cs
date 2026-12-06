namespace FantasyFootball.Application.Players;

/// <summary>Where the NFL bye weeks come from (GLOSSARY.md "Bye week").</summary>
public interface IByeWeekSource
{
    /// <summary>
    /// Every team's bye week, and the regular season's current week. Never throws for a failed read:
    /// it answers <see cref="ByeWeeks.Unknown"/>, so a bye week only ever decorates a response
    /// (docs/adr/0004). Cancellation still propagates.
    /// </summary>
    Task<ByeWeeks> GetAsync(CancellationToken ct = default);
}

/// <summary>
/// The NFL bye weeks as read at one moment: each team's bye week, found by team code, and the
/// regular season's current week. Both are null or empty when unknown, and a team nobody lists has
/// no bye week.
/// </summary>
public sealed class ByeWeeks(Func<string, int?> byeWeekOf, int? currentWeek)
{
    /// <summary>Nothing is known: no team has a bye week, and nobody is on a bye this week.</summary>
    public static ByeWeeks Unknown { get; } = new(_ => null, null);

    /// <summary>The team's bye week; null when unknown, or when there is no team.</summary>
    public int? ByeWeekOf(string? team) => string.IsNullOrWhiteSpace(team) ? null : byeWeekOf(team);

    /// <summary>True only in the regular season, and only for a team whose bye week is its current week.</summary>
    public bool IsOnByeThisWeek(string? team) => currentWeek is { } week && ByeWeekOf(team) == week;
}
