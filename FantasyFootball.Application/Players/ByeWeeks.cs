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
/// The NFL bye weeks as read at one moment. <paramref name="ByeWeekByTeam"/> maps a team code to its
/// bye week and must compare codes ignoring case; a team it does not list has no bye week.
/// <paramref name="CurrentWeek"/> is the regular season's current week, null outside the regular
/// season or when unknown.
/// </summary>
public sealed record ByeWeeks(IReadOnlyDictionary<string, int> ByeWeekByTeam, int? CurrentWeek)
{
    /// <summary>Nothing is known: no team has a bye week, and nobody is on a bye this week.</summary>
    public static ByeWeeks Unknown { get; } =
        new(new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase), null);

    /// <summary>The team's bye week; null when unknown, or when there is no team.</summary>
    public int? ByeWeekOf(string? team) =>
        !string.IsNullOrWhiteSpace(team) && ByeWeekByTeam.TryGetValue(team, out var week)
            ? week
            : null;

    /// <summary>True only in the regular season, and only for a team whose bye week is its current week.</summary>
    public bool IsOnByeThisWeek(string? team) => CurrentWeek is { } week && ByeWeekOf(team) == week;
}
