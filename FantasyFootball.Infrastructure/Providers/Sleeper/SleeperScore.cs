namespace FantasyFootball.Infrastructure.Providers.Sleeper;

/// <summary>The one reading of a side's score, shared by the bracket and This week.</summary>
internal static class SleeperScore
{
    /// <summary>
    /// The commissioner's correction, else the points. Sleeper sends 0 for a week that has not
    /// kicked off, so a zero counts as a score only once the week is <paramref name="over"/>.
    /// </summary>
    public static decimal? Of(SleeperMatchupEntry entry, bool over)
    {
        var points = entry.custom_points ?? entry.points;
        return over || points != 0 ? points : null;
    }
}
