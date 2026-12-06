namespace FantasyFootball.Infrastructure.Providers.Sleeper;

/// <summary>
/// One Sleeper league's waiver calendar, decoded from its settings. Recorded live across 13
/// leagues (wiki issue172-pr3-sleeper-evidence); nobody documents it:
/// <list type="bullet">
/// <item>Daily waivers: <c>daily_waivers_days</c> holds 2 bits per weekday, Sunday = 0. Code 1 is a
/// waiver day, 0 a free-agent day; 2 and 3 are not decoded. A run follows every day with a non-zero
/// code, at <c>daily_waivers_hour</c> Pacific the next morning.</item>
/// <item>Weekly run: <c>waiver_day_of_week</c> (Monday = 0), at <c>daily_waivers_hour</c> Pacific in
/// a daily league and 00:00 Pacific otherwise. Game-locked players clear there.</item>
/// <item>A release clears <see cref="ClaimLead"/> before <c>waiver_clear_days</c> × 24 h have passed:
/// at the first run from then in a daily league, right then in a weekly one.</item>
/// </list>
/// </summary>
internal sealed class SleeperWaiverRuns
{
    /// <summary>Claims on a release were processed 23.0–23.2 h (1 day) or 47.0–47.2 h (2) after it.</summary>
    public static readonly TimeSpan ClaimLead = TimeSpan.FromHours(1);

    private const int MaxDaysAhead = 9;

    private readonly bool _daily;
    private readonly int _hour;
    private readonly int _mask;
    private readonly DayOfWeek _weeklyDay;
    private readonly int _clearDays;

    private SleeperWaiverRuns(bool daily, int hour, int mask, DayOfWeek weeklyDay, int clearDays)
    {
        _daily = daily;
        _hour = hour;
        _mask = mask;
        _weeklyDay = weeklyDay;
        _clearDays = clearDays;
    }

    /// <summary>The calendar, or null when a setting it needs is missing or out of range.</summary>
    public static SleeperWaiverRuns? From(SleeperLeagueSettings? s)
    {
        if (
            s?.waiver_clear_days is not (>= 0 and int days)
            || s.waiver_day_of_week is not (>= 0 and <= 6 and int dow)
        )
            return null;
        var weeklyDay = (DayOfWeek)((dow + 1) % 7);
        return s.daily_waivers switch
        {
            0 => new SleeperWaiverRuns(false, 0, 0, weeklyDay, days),
            1 => Daily(s, weeklyDay, days),
            _ => null,
        };
    }

    private static SleeperWaiverRuns? Daily(
        SleeperLeagueSettings s,
        DayOfWeek weeklyDay,
        int days
    ) =>
        s
            is {
                daily_waivers_hour: >= 0 and <= 23 and int hour,
                daily_waivers_days: >= 0 and int mask
            }
            ? new SleeperWaiverRuns(true, hour, mask, weeklyDay, days)
            : null;

    /// <summary>The daily code in force at <paramref name="now"/>; 0 (free agency) in a weekly league.</summary>
    public int DayCode(DateTimeOffset now) =>
        _daily ? CodeOf(NflTime.PacificDate(now.AddHours(-_hour))) : 0;

    /// <summary>When a release at <paramref name="releasedAt"/> stops being claim-only.</summary>
    public DateTimeOffset ReleaseClears(DateTimeOffset releasedAt)
    {
        var due = releasedAt + TimeSpan.FromDays(_clearDays) - ClaimLead;
        return _daily ? FirstRun(due, inclusive: true) : due;
    }

    /// <summary>The first run after <paramref name="now"/>.</summary>
    public DateTimeOffset NextRun(DateTimeOffset now) => FirstRun(now, inclusive: false);

    /// <summary>The first weekly run after <paramref name="now"/>.</summary>
    public DateTimeOffset NextWeeklyRun(DateTimeOffset now) =>
        Days(now).Select(WeeklyRunOn).OfType<DateTimeOffset>().First(r => r > now);

    /// <summary>The last weekly run at or before <paramref name="now"/>.</summary>
    public DateTimeOffset LastWeeklyRun(DateTimeOffset now) =>
        Days(now.AddDays(-7)).Select(WeeklyRunOn).OfType<DateTimeOffset>().Last(r => r <= now);

    private DateTimeOffset FirstRun(DateTimeOffset from, bool inclusive) =>
        Days(from).SelectMany(RunsOn).First(r => inclusive ? r >= from : r > from);

    // Pacific days from the day before `from`, far enough ahead to hold the next weekly run.
    private static IEnumerable<DateOnly> Days(DateTimeOffset from)
    {
        var first = NflTime.PacificDate(from).AddDays(-1);
        return Enumerable.Range(0, MaxDaysAhead).Select(first.AddDays);
    }

    private IEnumerable<DateTimeOffset> RunsOn(DateOnly day)
    {
        if (WeeklyRunOn(day) is { } weekly)
            yield return weekly;
        else if (_daily && CodeOf(day.AddDays(-1)) != 0)
            yield return NflTime.AtPacific(day, _hour);
    }

    private DateTimeOffset? WeeklyRunOn(DateOnly day) =>
        day.DayOfWeek == _weeklyDay ? NflTime.AtPacific(day, _hour) : null;

    private int CodeOf(DateOnly day) => (_mask >> (2 * (int)day.DayOfWeek)) & 3;
}
