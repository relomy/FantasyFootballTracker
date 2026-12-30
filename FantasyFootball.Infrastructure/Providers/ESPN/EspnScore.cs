namespace FantasyFootball.Infrastructure.Providers.Espn;

/// <summary>Who ESPN says won a schedule entry.</summary>
internal enum EspnWinner
{
    None,
    Home,
    Away,
}

/// <summary>What a schedule entry says: who won, whether it is over, and each side's score.</summary>
internal readonly record struct EspnGameResult(
    EspnWinner Winner,
    bool Over,
    decimal? HomeScore,
    decimal? AwayScore
);

/// <summary>
/// The one reading of an ESPN schedule entry's result, shared by the bracket and This week.
/// </summary>
internal static class EspnScore
{
    /// <summary>
    /// Reads ESPN's <c>winner</c> ("HOME", "AWAY", "TIE", "UNDECIDED" or missing) and the sides'
    /// points. A tie is over with no winner; a higher score is never a winner. A game from a past
    /// week (<paramref name="pastWeek"/>) is over whatever the winner says.
    /// </summary>
    public static EspnGameResult Read(
        string? winner,
        EspnSidePoints home,
        EspnSidePoints away,
        bool pastWeek = false
    )
    {
        var over = winner is "HOME" or "AWAY" or "TIE" || pastWeek;
        var named = winner switch
        {
            "HOME" => EspnWinner.Home,
            "AWAY" => EspnWinner.Away,
            _ => EspnWinner.None,
        };
        return new(named, over, Of(home, over), Of(away, over));
    }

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
