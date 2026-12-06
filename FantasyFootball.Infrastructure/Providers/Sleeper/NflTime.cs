using System.Globalization;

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

    /// <summary>The Eastern calendar day of <paramref name="instant"/>, as the schedule writes it.</summary>
    public static string EasternDate(DateTimeOffset instant) =>
        TimeZoneInfo
            .ConvertTime(instant, Eastern)
            .ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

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
