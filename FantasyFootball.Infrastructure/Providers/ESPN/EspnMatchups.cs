namespace FantasyFootball.Infrastructure.Providers.Espn;

/// <summary>Reads an ESPN schedule: who a team plays in a matchup period.</summary>
internal static class EspnMatchups
{
    /// <summary>
    /// The team paired with <paramref name="teamId"/> in <paramref name="period"/>; null when the
    /// team has no entry that period or is on a bye (a home side with no away side).
    /// </summary>
    public static int? OpponentOf(EspnSchedule schedule, int period, int teamId)
    {
        foreach (var entry in schedule.Entries.Where(e => e.MatchupPeriodId == period))
        {
            if (entry.HomeTeamId == teamId && entry.AwayTeamId is { } away)
                return away;
            if (entry.AwayTeamId == teamId && entry.HomeTeamId is { } home)
                return home;
        }
        return null;
    }
}
