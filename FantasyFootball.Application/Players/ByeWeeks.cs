using FantasyFootball.Application.Dtos;

namespace FantasyFootball.Application.Players;

/// <summary>Why a bye week could not be determined (GLOSSARY.md "Bye week").</summary>
public enum ByeReason
{
    ReadFailed,
    TeamUnmatched,
}

/// <summary>Where the NFL bye weeks come from (GLOSSARY.md "Bye week").</summary>
public interface IByeWeekSource
{
    /// <summary>
    /// Every team's bye week, and the regular season's current week. Never throws for a failed read:
    /// it answers <see cref="ByeWeeks.Failed"/>, so a bye week only ever decorates a response and is
    /// reported unknown (docs/adr/0004). Cancellation still propagates.
    /// </summary>
    Task<ByeWeeks> GetAsync(CancellationToken ct = default);
}

/// <summary>
/// The NFL bye weeks as read at one moment. <paramref name="ByeWeekByTeam"/> maps a team code to its
/// bye week and must compare codes ignoring case. <paramref name="CurrentWeek"/> is the regular
/// season's current week, null outside the regular season. <paramref name="ReadFailed"/> marks a read
/// that failed: every answer is then unknown.
/// </summary>
public sealed record ByeWeeks(
    IReadOnlyDictionary<string, int> ByeWeekByTeam,
    int? CurrentWeek,
    bool ReadFailed = false
)
{
    /// <summary>The read failed: every bye week is unknown (read failed).</summary>
    public static ByeWeeks Failed { get; } =
        new(new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase), null, true);

    /// <summary>The team's bye week: known (null with no team), or unknown with a reason.</summary>
    public Checked<int?, ByeReason> ByeWeekOf(string? team) =>
        ReadFailed ? ReadFailedWeek : WeekOfTeam(team);

    /// <summary>
    /// Known true only in the regular season, for a team whose bye week is the current week. No team,
    /// or no current week (the offseason), is a known false.
    /// </summary>
    public Checked<bool, ByeReason> IsOnByeThisWeek(string? team) =>
        CurrentWeek is { } current ? OnBye(ByeWeekOf(team), current) : OffSeason();

    private static Checked<int?, ByeReason> ReadFailedWeek { get; } =
        Checked<int?, ByeReason>.Unknown(ByeReason.ReadFailed);

    private Checked<int?, ByeReason> WeekOfTeam(string? team) =>
        HasNoTeam(team) ? Checked<int?, ByeReason>.Of(null) : ListedWeek(team!);

    private Checked<int?, ByeReason> ListedWeek(string team) =>
        ByeWeekByTeam.TryGetValue(team, out var week)
            ? Checked<int?, ByeReason>.Of(week)
            : Checked<int?, ByeReason>.Unknown(ByeReason.TeamUnmatched);

    private Checked<bool, ByeReason> OffSeason() =>
        ReadFailed
            ? Checked<bool, ByeReason>.Unknown(ByeReason.ReadFailed)
            : Checked<bool, ByeReason>.Of(false);

    private static Checked<bool, ByeReason> OnBye(Checked<int?, ByeReason> bye, int current) =>
        bye switch
        {
            Checked<int?, ByeReason>.Known known => Checked<bool, ByeReason>.Of(
                known.Value == current
            ),
            Checked<int?, ByeReason>.UnknownCase unknown => Checked<bool, ByeReason>.Unknown(
                unknown.Reason
            ),
            _ => throw new System.Diagnostics.UnreachableException(),
        };

    // "FA" is the catalog's stand-in for no team.
    private static bool HasNoTeam(string? team) =>
        string.IsNullOrWhiteSpace(team) || team.Equals("FA", StringComparison.OrdinalIgnoreCase);
}
