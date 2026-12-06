using FantasyFootball.Application.Ownership;

namespace FantasyFootball.Infrastructure.Providers.Sleeper;

/// <summary>
/// Free agent or On waivers for a player on no roster in a Sleeper league, from the research's
/// steps 2–7 (wiki 2026-12-05-waiver-status-research, checked live in
/// issue172-pr3-sleeper-evidence). Null means no answer: Unknown (Waiver status unavailable).
/// <list type="bullet">
/// <item>A release keeps the player on waivers until it clears (24-hour rule: never).</item>
/// <item>On a daily waiver day every such player is on waivers until the next run; a day coded
/// 2 or 3 has no answer.</item>
/// <item>In the regular season, a player whose game kicked off after the league's last weekly run
/// is locked until its next one: last week's game from the schedule's game days, this week's when
/// it has also started. Without the player's games the lock cannot be told.</item>
/// <item>The latest clear time wins; a lock that cannot be told leaves it unknown.</item>
/// </list>
/// </summary>
internal static class SleeperWaiverRules
{
    public static WaiverStatus? StatusOf(
        SleeperWaiverRuns runs,
        SleeperRelease release,
        bool inSeason,
        SleeperPlayerGames? games,
        DateTimeOffset now
    )
    {
        var code = runs.DayCode(now);
        if (release.Kind == SleeperReleaseKind.Unsettled || code > 1)
            return null;

        var lockState = inSeason ? LockOf(runs.LastWeeklyRun(now), games) : Lock.None;
        var latest = ClearTimes(runs, release, code == 1, lockState, now)
            .Where(c => c > now)
            .DefaultIfEmpty()
            .Max();
        if (latest == default)
            return lockState == Lock.Unknown ? null : new WaiverStatus.FreeAgent();
        return new WaiverStatus.OnWaivers(
            lockState == Lock.Unknown && runs.NextWeeklyRun(now) > latest ? null : latest
        );
    }

    // When each rule holding the player on waivers lets go: the release, the waiver day, the lock.
    private static IEnumerable<DateTimeOffset> ClearTimes(
        SleeperWaiverRuns runs,
        SleeperRelease release,
        bool waiverDay,
        Lock lockState,
        DateTimeOffset now
    )
    {
        if (release.Kind == SleeperReleaseKind.ToWaivers)
            yield return runs.ReleaseClears(release.At);
        if (waiverDay)
            yield return runs.NextRun(now);
        if (lockState == Lock.Locked)
            yield return runs.NextWeeklyRun(now);
    }

    private enum Lock
    {
        None,
        Locked,
        Unknown,
    }

    private static Lock LockOf(DateTimeOffset lastRun, SleeperPlayerGames? games)
    {
        if (games is not { } g)
            return Lock.Unknown;
        // Last week's game has been played; this week's locks only once it has started.
        var lastWeek = After(g.LastWeek, lastRun);
        var thisWeek = g.ThisWeekStart switch
        {
            GameStart.NotStarted => false,
            GameStart.Started => After(g.ThisWeek, lastRun),
            _ => After(g.ThisWeek, lastRun) is false ? false : null,
        };
        if (lastWeek is true || thisWeek is true)
            return Lock.Locked;
        return lastWeek is null || thisWeek is null ? Lock.Unknown : Lock.None;
    }

    // A bye never locks; a run on the game day after the first kickoff can't be ordered with it.
    private static bool? After(DateOnly? gameDay, DateTimeOffset run) =>
        gameDay is { } day ? NflTime.KickedOffAfter(day, run) : false;
}
