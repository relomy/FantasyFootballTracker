using FantasyFootball.Application.Dtos;

namespace FantasyFootball.Infrastructure.Providers.Espn;

/// <summary>The placement games between playoff teams, earliest first.</summary>
internal static class EspnPlayoffPlacements
{
    public static List<EspnPlayoffGame> Build(
        EspnPlayoffSeason season,
        List<List<EspnPlayoffGame>> rounds
    )
    {
        var games = Enumerable
            .Range(season.RegularPeriods + 1, rounds.Count)
            .SelectMany(season.PlacementGames)
            .Where(e => e.Away is not null)
            .Select(e => Placed(season, rounds, e))
            .ToList();
        if (ThirdPlaceToCome(season, rounds) is { } third)
            games.Add(third);
        return [.. games.OrderBy(g => g.Period).ThenBy(g => g.Place ?? int.MaxValue)];
    }

    private static EspnPlayoffGame Placed(
        EspnPlayoffSeason season,
        List<List<EspnPlayoffGame>> rounds,
        EspnPlayoffEntry entry
    )
    {
        var game = EspnPlayoffGame.Listed(season, entry, season.Seed);
        var final = game.Period == season.RegularPeriods + rounds.Count;
        return final ? game.WithPlace(PlaceOf(game, rounds)) : game;
    }

    // Certain only when the two teams are the only two to go out in the same round: then the game
    // is for the first place below everyone who went further.
    private static int? PlaceOf(EspnPlayoffGame game, List<List<EspnPlayoffGame>> rounds)
    {
        var teamsBelow = 1 << rounds.Count;
        foreach (var round in rounds)
        {
            teamsBelow /= 2;
            var played = round.Where(g => !g.IsBye).ToList();
            var losers = played
                .Where(g => g.WinnerTeamId is not null)
                .SelectMany(g => g.TeamIds.Where(t => t != g.WinnerTeamId))
                .ToList();
            if (played.Count == 2 && game.TeamIds.All(losers.Contains))
                return teamsBelow + 1;
        }
        return null;
    }

    // ESPN lists the last week's games late; the semifinals already say who plays for third.
    private static EspnPlayoffGame? ThirdPlaceToCome(
        EspnPlayoffSeason season,
        List<List<EspnPlayoffGame>> rounds
    )
    {
        var last = season.RegularPeriods + rounds.Count;
        if (!season.Consolation || rounds.Count < 2)
            return null;
        var semifinals = rounds[^2];
        var listed = season.BracketGames(last).Count + season.PlacementGames(last).Count;
        if (listed > 0 || semifinals.Exists(g => g.IsBye))
            return null;
        var spots = semifinals.Select(g => g.Sends(PlayoffOutcome.Loser, season)).ToArray();
        return EspnPlayoffGame.ToCome(last, spots).WithPlace(3);
    }
}
