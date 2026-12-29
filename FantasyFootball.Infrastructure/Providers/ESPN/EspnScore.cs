namespace FantasyFootball.Infrastructure.Providers.Espn;

/// <summary>The one reading of a side's score, shared by the bracket and This week.</summary>
internal static class EspnScore
{
    /// <summary>
    /// The running score while the week is in progress, otherwise the total. Null when there is no
    /// score to show: a zero total counts only once the game is <paramref name="over"/>.
    /// </summary>
    public static decimal? Of(EspnSidePoints points, bool over)
    {
        if (points.Live is { } live)
            return live;
        return over || points.Total != 0 ? points.Total : null;
    }
}
