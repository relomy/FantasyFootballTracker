using FantasyFootball.Application.Dtos;

namespace FantasyFootball.Infrastructure.Providers.Espn;

/// <summary>A side of a game while the bracket is built.</summary>
internal abstract record EspnSpot
{
    internal sealed record Team(int TeamId, decimal? Score) : EspnSpot;

    internal sealed record Awaited(PlayoffOutcome Outcome, int[] Seeds) : EspnSpot;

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
        var winner = bye ? null : WinnerOf(entry);
        var over = winner is not null || entry.MatchupPeriodId < season.CurrentPeriod;
        var spots = sides
            .Select(s => new EspnSpot.Team(s.TeamId, bye ? null : ScoreOf(s, over)))
            .ToList<EspnSpot>();
        return new EspnPlayoffGame(entry.MatchupPeriodId, spots)
        {
            WinnerTeamId = winner,
            Scored = sides.Exists(s => s.TotalPointsLive is not null || s.TotalPoints != 0),
        };
    }

    // ESPN's word only: a higher score is not a winner.
    private static int? WinnerOf(EspnPlayoffEntry entry) =>
        entry.Winner switch
        {
            "HOME" => entry.Home?.TeamId,
            "AWAY" => entry.Away?.TeamId,
            _ => null,
        };

    private static decimal? ScoreOf(EspnPlayoffSide side, bool over)
    {
        if (side.TotalPointsLive is { } live)
            return live;
        return over || side.TotalPoints != 0 ? side.TotalPoints : null;
    }

    public PlayoffStatus Status(int currentPeriod)
    {
        if (WinnerTeamId is not null || Period < currentPeriod)
            return PlayoffStatus.Final;
        return Period == currentPeriod && Scored ? PlayoffStatus.Live : PlayoffStatus.Upcoming;
    }

    /// <summary>Who this game sends on: its winner or loser, a bye's team, or who is awaited.</summary>
    public EspnSpot Sends(PlayoffOutcome outcome, EspnPlayoffSeason season)
    {
        if (IsBye)
            return new EspnSpot.Team(TeamIds.Single(), null);
        if (WinnerTeamId is { } winner)
        {
            var id = outcome == PlayoffOutcome.Winner ? winner : TeamIds.Single(t => t != winner);
            return new EspnSpot.Team(id, null);
        }
        var seeds = TeamIds.Select(season.Seed).Order().ToArray();
        return seeds.Length == 2 ? new EspnSpot.Awaited(outcome, seeds) : new EspnSpot.Open();
    }
}
