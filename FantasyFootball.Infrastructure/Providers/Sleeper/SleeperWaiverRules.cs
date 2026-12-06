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
/// <item>In the regular season, a player whose game has started is locked until the next weekly
/// run. "Has started" describes the NFL week from Wednesday 00:00 Pacific, so it only clears a
/// player once the league's weekly run has passed in that week.</item>
/// <item>The latest clear time wins; a lock that cannot be told leaves it unknown.</item>
/// </list>
/// </summary>
internal static class SleeperWaiverRules
{
    public static WaiverStatus? StatusOf(
        SleeperWaiverRuns runs,
        SleeperRelease release,
        bool inSeason,
        GameStart game,
        DateTimeOffset now
    )
    {
        var code = runs.DayCode(now);
        if (release.Kind == SleeperReleaseKind.Unsettled || code > 1)
            return null;

        var lockState = inSeason ? LockOf(runs, game, now) : Lock.None;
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

    private static Lock LockOf(SleeperWaiverRuns runs, GameStart game, DateTimeOffset now) =>
        game switch
        {
            GameStart.Started => Lock.Locked,
            // Last week's lock holds until the weekly run; "not started" speaks of this week.
            GameStart.NotStarted when runs.LastWeeklyRun(now) >= NflTime.WeekStart(now) =>
                Lock.None,
            _ => Lock.Unknown,
        };
}
