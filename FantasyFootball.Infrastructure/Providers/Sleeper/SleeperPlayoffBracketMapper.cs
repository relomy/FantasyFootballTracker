using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Errors;

namespace FantasyFootball.Infrastructure.Providers.Sleeper;

/// <summary>
/// A Sleeper bracket as the provider-neutral one. <paramref name="matchups"/> holds each started
/// playoff week's entries by roster id.
/// </summary>
internal sealed class SleeperPlayoffBracketMapper(
    SleeperPlayoffSeason season,
    SleeperPlayoffTree tree,
    IReadOnlyDictionary<int, int> seeds,
    IReadOnlyDictionary<int, string> teamNames,
    IReadOnlyDictionary<int, IReadOnlyDictionary<int, SleeperMatchupEntry>> matchups
)
{
    public PlayoffBracketDto Bracket() =>
        new(tree.Rounds.Select(Round).ToList(), tree.PlacementGames.Select(Game).ToList());

    private PlayoffRoundDto Round(IReadOnlyList<SleeperGame> games)
    {
        var dtos = games.Select(Game).ToList();
        var status = PlayoffRules.RoundStatus(
            dtos.Where(g => g.Spots.Count > 1).Select(g => g.Status)
        );
        return new PlayoffRoundDto([season.Week(games[0].Round)], status, dtos);
    }

    private PlayoffGameDto Game(SleeperGame game)
    {
        var week = season.Week(game.Round);
        var spots = game.Sides.Select(s => Spot(game, s)).ToList();
        var status = PlayoffRules.GameStatus(
            game.Winner is not null,
            week,
            season.CurrentWeek,
            scored: spots.Exists(s => s.Score is not null),
            game.IsBye
        );
        return new PlayoffGameDto(
            game.Id,
            [week],
            status,
            ThisWeek: PlayoffRules.ThisWeek(game.IsBye, week, season.CurrentWeek, status),
            game.Place,
            spots,
            game.Winner is { } winner ? TeamIds.ForRoster(winner) : null,
            game.From.Select(f => f.Id).ToList()
        );
    }

    private PlayoffSpotDto Spot(SleeperGame game, SleeperSide side)
    {
        if (side is { RosterId: null, Outcome: { } outcome })
        {
            return PlayoffSpotDto.Awaited(outcome, IdOf(side.FromMatch));
        }

        var id = side.RosterId
            ?? throw new ProviderUnavailableException(
                "Sleeper's playoff bracket has a side with no team or feeding game."
            );

        return PlayoffSpotDto.Team(
            TeamIds.ForRoster(id),
            teamNames.TryGetValue(id, out var name) ? name : TeamIds.FallbackName(id),
            seeds.TryGetValue(id, out var seed) ? seed : null,
            game.IsBye ? null : Score(game, id)
        );
    }

    private decimal? Score(SleeperGame game, int rosterId)
    {
        var week = season.Week(game.Round);
        if (week > season.CurrentWeek)
            return null;
        if (!matchups[week].TryGetValue(rosterId, out var entry))
            throw new ProviderUnavailableException(
                $"Sleeper sent no week {week} score for a playoff team."
            );
        return SleeperScore.Of(entry, week < season.CurrentWeek || game.Winner is not null);
    }

    private string IdOf(int? match) =>
        tree.Rounds.SelectMany(r => r)
            .Concat(tree.PlacementGames)
            .FirstOrDefault(g => g.Match == match)
            ?.Id
        ?? throw new ProviderUnavailableException(
            "Sleeper's playoff bracket names a game it does not list."
        );
}
