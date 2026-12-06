using FantasyFootball.Application.Ownership;

namespace FantasyFootball.Infrastructure.Providers.Sleeper;

/// <summary>
/// A player's NFL games around now, for the game lock: the Eastern game days of last week's and
/// this week's games (null: a bye, or no team), and whether this week's has started.
/// </summary>
internal readonly record struct SleeperPlayerGames(
    DateOnly? LastWeek,
    DateOnly? ThisWeek,
    GameStart ThisWeekStart
);

/// <summary>
/// Each team's game days in one regular-season week and the week before, from Sleeper's schedule.
/// A team without a game that week had a bye; a canceled game was never played.
/// </summary>
internal sealed class SleeperTeamGames
{
    private readonly Dictionary<string, DateOnly> _lastWeek;
    private readonly Dictionary<string, DateOnly> _thisWeek;

    private SleeperTeamGames(
        Dictionary<string, DateOnly> lastWeek,
        Dictionary<string, DateOnly> thisWeek
    )
    {
        _lastWeek = lastWeek;
        _thisWeek = thisWeek;
    }

    /// <summary>
    /// Week <paramref name="week"/> and the one before; null when the schedule lists no game that
    /// week or a game without a day.
    /// </summary>
    public static SleeperTeamGames? From(IEnumerable<SleeperScheduleGame> season, int week)
    {
        var played = season
            .Where(g => (g.week == week || g.week == week - 1) && g.status != "canceled")
            .ToList();
        if (!played.Any(g => g.week == week) || played.Any(g => g.Day is null))
            return null;
        return new(DaysByTeam(played, week - 1), DaysByTeam(played, week));
    }

    public SleeperPlayerGames Of(string team, GameStart thisWeekStart) =>
        new(Day(_lastWeek, team), Day(_thisWeek, team), thisWeekStart);

    private static DateOnly? Day(Dictionary<string, DateOnly> days, string team) =>
        days.TryGetValue(team, out var day) ? day : null;

    private static Dictionary<string, DateOnly> DaysByTeam(
        IEnumerable<SleeperScheduleGame> games,
        int week
    )
    {
        var days = new Dictionary<string, DateOnly>(StringComparer.Ordinal);
        foreach (var game in games.Where(g => g.week == week))
        {
            if (game.Day is not { } day)
                continue;
            foreach (var team in new[] { game.home, game.away }.OfType<string>())
                days[team] = day;
        }
        return days;
    }
}
