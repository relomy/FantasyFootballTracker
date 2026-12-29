using FantasyFootball.Application.Errors;

namespace FantasyFootball.Infrastructure.Providers.Sleeper;

/// <summary>Where a league's playoffs stand: the weeks they cover and the week it is now.</summary>
internal sealed record SleeperPlayoffSeason(int FirstWeek, int Teams, int CurrentWeek)
{
    // The only round type whose weeks are confirmed: one week a round.
    private const int OneWeekRounds = 0;

    public int Rounds =>
        int.Log2((int)System.Numerics.BitOperations.RoundUpToPowerOf2((uint)Teams));

    public int Week(int round) => FirstWeek + round - 1;

    public int LastWeekStarted => Math.Min(CurrentWeek, Week(Rounds));

    /// <summary>
    /// Null before the playoffs start, for a league without playoffs and for rounds longer than a
    /// week. Throws when the league or the NFL state lacks what this needs (docs/adr/0004).
    /// </summary>
    public static SleeperPlayoffSeason? From(SleeperLeague? league, SleeperState? state)
    {
        if (
            league is not { settings: { playoff_week_start: { } first, playoff_teams: { } teams } }
            || !int.TryParse(state?.season, out var season)
        )
            throw new ProviderUnavailableException(
                "Sleeper's league settings or NFL season could not be loaded."
            );

        if (first < 1 || teams < 2 || league.settings.playoff_round_type != OneWeekRounds)
            return null;

        var now = CurrentWeekOf(league.season, season, state);
        return now >= first ? new SleeperPlayoffSeason(first, teams, now.Value) : null;
    }

    // Later than any week, so every round of a finished season is past.
    private const int SeasonFinished = int.MaxValue;

    // Null before the regular season.
    private static int? CurrentWeekOf(int leagueSeason, int nflSeason, SleeperState state)
    {
        if (leagueSeason != nflSeason)
            return leagueSeason < nflSeason ? SeasonFinished : null;
        return state.season_type switch
        {
            "regular" => state.week
                ?? throw new ProviderUnavailableException("Sleeper's NFL state names no week."),
            "post" => SeasonFinished,
            _ => null,
        };
    }
}
