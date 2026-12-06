namespace FantasyFootball.Infrastructure.Providers.Sleeper;

/// <summary>
/// The two clocks Sleeper keeps: waiver runs are Pacific wall-clock times (DST included), and the
/// schedule's game dates are US Eastern days. The NFL week (Sleeper's leg, ESPN's NFL calendar)
/// starts Wednesday 00:00 Pacific (wiki issue172-pr3-sleeper-evidence).
/// </summary>
internal static class NflTime
{
    public static readonly TimeZoneInfo Pacific = TimeZoneInfo.FindSystemTimeZoneById(
        "America/Los_Angeles"
    );
    public static readonly TimeZoneInfo Eastern = TimeZoneInfo.FindSystemTimeZoneById(
        "America/New_York"
    );

    public static DateOnly PacificDate(DateTimeOffset instant) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instant, Pacific).DateTime);

    /// <summary>The earliest kickoff on any game day: 09:30 Eastern, a London game.</summary>
    public static readonly TimeOnly EarliestKickoff = new(9, 30);

    /// <summary>The Eastern day of <paramref name="instant"/>, as the schedule dates games.</summary>
    public static DateOnly EasternDate(DateTimeOffset instant) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instant, Eastern).DateTime);

    /// <summary>
    /// Whether a game on Eastern day <paramref name="gameDay"/> kicked off after
    /// <paramref name="instant"/>. The schedule has no kickoff times, so an instant on the game day
    /// itself, after <see cref="EarliestKickoff"/>, has no answer (null).
    /// </summary>
    public static bool? KickedOffAfter(DateOnly gameDay, DateTimeOffset instant)
    {
        var eastern = TimeZoneInfo.ConvertTime(instant, Eastern).DateTime;
        var day = DateOnly.FromDateTime(eastern);
        if (gameDay != day)
            return gameDay > day;
        return TimeOnly.FromDateTime(eastern) < EarliestKickoff ? true : null;
    }

    /// <summary>
    /// <paramref name="hour"/>:00 Pacific on <paramref name="date"/>. An hour the spring-forward
    /// skips reads as the hour after it.
    /// </summary>
    public static DateTimeOffset AtPacific(DateOnly date, int hour)
    {
        var local = date.ToDateTime(new TimeOnly(hour, 0), DateTimeKind.Unspecified);
        if (Pacific.IsInvalidTime(local))
            local = local.AddHours(1);
        return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(local, Pacific), TimeSpan.Zero);
    }

    /// <summary>The start of the NFL week holding <paramref name="instant"/>: Wednesday 00:00 Pacific.</summary>
    public static DateTimeOffset WeekStart(DateTimeOffset instant)
    {
        var date = PacificDate(instant);
        var back = ((int)date.DayOfWeek - (int)DayOfWeek.Wednesday + 7) % 7;
        return AtPacific(date.AddDays(-back), 0);
    }
}
