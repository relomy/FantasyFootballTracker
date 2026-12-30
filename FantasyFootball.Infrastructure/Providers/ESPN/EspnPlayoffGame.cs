using FantasyFootball.Application.Dtos;

namespace FantasyFootball.Infrastructure.Providers.Espn;

/// <summary>A side of a game while the bracket is built.</summary>
internal abstract record EspnSpot
{
    internal sealed record Team(int TeamId, decimal? Score) : EspnSpot;

    internal sealed record Awaited(PlayoffOutcome Outcome, EspnPlayoffGame Game) : EspnSpot;

    internal sealed record Open : EspnSpot;
}

/// <summary>One game of the bracket or of the placement games, listed by ESPN or still to come.</summary>
internal sealed class EspnPlayoffGame
{
    private EspnPlayoffGame(int period, IReadOnlyList<EspnSpot> spots)
    {
        Period = period;
        Spots = spots;
    }

    public int Period { get; }
    public IReadOnlyList<EspnSpot> Spots { get; }

    /// <summary>The games of the round before that fill the spots, top to bottom.</summary>
    public IReadOnlyList<EspnPlayoffGame> From { get; private init; } = [];

    public int? WinnerTeamId { get; private init; }
    public bool Scored { get; private init; }
    public int? Place { get; private init; }
    public string Id { get; set; } = "";

    public EspnPlayoffGame WithFeeders(IReadOnlyList<EspnPlayoffGame> from) =>
        new(Period, Spots)
        {
            From = from,
            WinnerTeamId = WinnerTeamId,
            Scored = Scored,
            Place = Place,
        };

    public EspnPlayoffGame WithPlace(int? place) =>
        new(Period, Spots)
        {
            From = From,
            WinnerTeamId = WinnerTeamId,
            Scored = Scored,
            Place = place,
        };

    public bool IsBye => Spots.Count == 1;

    public IEnumerable<int> TeamIds => Spots.OfType<EspnSpot.Team>().Select(t => t.TeamId);

    public static EspnPlayoffGame ToCome(int period, params EspnSpot[] spots) => new(period, spots);

    /// <summary>A game ESPN lists, its sides in the order <paramref name="order"/> gives.</summary>
    public static EspnPlayoffGame Listed(
        EspnPlayoffSeason season,
        EspnPlayoffEntry entry,
        Func<int, int> order
    )
    {
        var sides = new[] { entry.Home, entry.Away }
            .OfType<EspnPlayoffSide>()
            .OrderBy(s => order(s.TeamId))
            .ToList();
        var bye = sides.Count == 1;
        var result = EspnScore.Read(
            entry.Winner,
            Points(entry.Home),
            Points(entry.Away),
            entry.MatchupPeriodId < season.CurrentPeriod
        );
        var winner = bye ? null : WinnerOf(entry, result);
        var spots = sides
            .Select(s => new EspnSpot.Team(s.TeamId, ScoreOf(s, entry, result, bye)))
            .ToList<EspnSpot>();
        return new EspnPlayoffGame(entry.MatchupPeriodId, spots)
        {
            WinnerTeamId = winner,
            Scored = sides.Exists(HasPoints),
        };
    }

    private static bool HasPoints(EspnPlayoffSide side) =>
        side.TotalPointsLive is not null || side.TotalPoints is not (null or 0);

    private static EspnSidePoints Points(EspnPlayoffSide? side) =>
        side is null ? default : new(side.TotalPoints, side.TotalPointsLive);

    private static decimal? ScoreOf(
        EspnPlayoffSide side,
        EspnPlayoffEntry entry,
        EspnGameResult result,
        bool bye
    )
    {
        if (bye)
            return null;
        return ReferenceEquals(side, entry.Home) ? result.HomeScore : result.AwayScore;
    }

    // ESPN's word only: a higher score is not a winner, and a tie has none.
    private static int? WinnerOf(EspnPlayoffEntry entry, EspnGameResult result) =>
        result.Winner switch
        {
            EspnWinner.Home => entry.Home?.TeamId,
            EspnWinner.Away => entry.Away?.TeamId,
            _ => null,
        };

    public PlayoffStatus Status(int currentPeriod) =>
        PlayoffRules.GameStatus(WinnerTeamId is not null, Period, currentPeriod, Scored, IsBye);

    /// <summary>Who this game sends on: its winner or loser, a bye's team, or who is awaited.</summary>
    public EspnSpot Sends(PlayoffOutcome outcome)
    {
        if (IsBye)
            return new EspnSpot.Team(TeamIds.Single(), null);
        if (WinnerTeamId is { } winner)
        {
            var id = outcome == PlayoffOutcome.Winner ? winner : TeamIds.Single(t => t != winner);
            return new EspnSpot.Team(id, null);
        }
        return new EspnSpot.Awaited(outcome, this);
    }
}
