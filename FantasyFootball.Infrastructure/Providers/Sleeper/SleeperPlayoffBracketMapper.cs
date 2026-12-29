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
        var statuses = dtos.Where(g => g.Spots.Count > 1).Select(g => g.Status).Distinct().ToList();
        var status = statuses is [var only] ? only : PlayoffStatus.Live;
        return new PlayoffRoundDto([season.Week(games[0].Round)], status, dtos);
    }

    private PlayoffGameDto Game(SleeperGame game)
    {
        var week = season.Week(game.Round);
        var spots = game.Sides.Select(s => Spot(game, s)).ToList();
        var status = Status(game, spots);
        return new PlayoffGameDto(
            game.Id,
            [week],
            status,
            ThisWeek: !game.IsBye && week == season.CurrentWeek && status != PlayoffStatus.Final,
            game.Place,
            spots,
            game.Winner is { } winner ? TeamIds.ForRoster(winner) : null,
            game.From.Select(f => f.Id).ToList()
        );
    }

    private PlayoffStatus Status(SleeperGame game, List<PlayoffSpotDto> spots)
    {
        var week = season.Week(game.Round);
        if (game.Winner is not null || week < season.CurrentWeek)
            return PlayoffStatus.Final;
        var scored = spots.Exists(s => s.Score is not null);
        return week == season.CurrentWeek && scored ? PlayoffStatus.Live : PlayoffStatus.Upcoming;
    }

    private PlayoffSpotDto Spot(SleeperGame game, SleeperSide side)
    {
        if (side.RosterId is not { } id)
        {
            return PlayoffSpotDto.Awaited(side.Outcome, IdOf(side.FromMatch));
        }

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
