using System.Globalization;
using FantasyFootball.Application.Dtos;

namespace FantasyFootball.Infrastructure.Providers.Espn;

/// <summary>An ESPN playoff season as the provider-neutral bracket.</summary>
internal static class EspnPlayoffBracketMapper
{
    public static PlayoffBracketDto Bracket(EspnPlayoffSeason season)
    {
        var rounds = EspnPlayoffTree.Build(season);
        var placements = EspnPlayoffPlacements.Build(season, rounds);
        Name(rounds, placements);

        return new PlayoffBracketDto(
            rounds.Select((games, i) => Round(season, i, games)).ToList(),
            placements.Select(g => Game(season, g)).ToList()
        );
    }

    private static void Name(List<List<EspnPlayoffGame>> rounds, List<EspnPlayoffGame> placements)
    {
        for (var r = 0; r < rounds.Count; r++)
        {
            Number(rounds[r], $"r{(r + 1).ToString(CultureInfo.InvariantCulture)}g");
        }
        Number(placements, "p");
    }

    private static void Number(List<EspnPlayoffGame> games, string prefix)
    {
        for (var i = 0; i < games.Count; i++)
            games[i].Id = prefix + (i + 1).ToString(CultureInfo.InvariantCulture);
    }

    private static PlayoffRoundDto Round(
        EspnPlayoffSeason season,
        int index,
        List<EspnPlayoffGame> games
    )
    {
        var statuses = games
            .Where(g => !g.IsBye)
            .Select(g => g.Status(season.CurrentPeriod))
            .Distinct()
            .ToList();
        var status = statuses switch
        {
            [var only] => only,
            _ => PlayoffStatus.Live,
        };
        return new PlayoffRoundDto(
            season.Weeks(season.RegularPeriods + index + 1),
            status,
            games.Select(g => Game(season, g)).ToList()
        );
    }

    private static PlayoffGameDto Game(EspnPlayoffSeason season, EspnPlayoffGame game)
    {
        var status = game.Status(season.CurrentPeriod);
        return new PlayoffGameDto(
            game.Id,
            season.Weeks(game.Period),
            status,
            ThisWeek: !game.IsBye
                && game.Period == season.CurrentPeriod
                && status != PlayoffStatus.Final,
            game.Place,
            game.Spots.Select(s => Spot(season, s)).ToList(),
            game.WinnerTeamId is { } winner ? Id(winner) : null,
            game.From.Select(f => f.Id).ToList()
        );
    }

    private static PlayoffSpotDto Spot(EspnPlayoffSeason season, EspnSpot spot) =>
        spot switch
        {
            EspnSpot.Team t => PlayoffSpotDto.Team(
                Id(t.TeamId),
                season.TeamName(t.TeamId),
                season.Seed(t.TeamId),
                t.Score
            ),
            EspnSpot.Awaited a => PlayoffSpotDto.Awaited(a.Outcome, a.Game.Id),
            _ => PlayoffSpotDto.Open(),
        };

    private static string Id(int teamId) => teamId.ToString(CultureInfo.InvariantCulture);
}
