using FantasyFootball.Application.Ownership;
using FantasyFootball.Application.Players;
using Microsoft.Extensions.Logging;

namespace FantasyFootball.Infrastructure.Providers.Sleeper;

/// <summary>
/// "Has this player's NFL game started" from Sleeper's undocumented schedule feed, for the regular
/// season's current week: a game in progress or complete has started, one still pre_game has not.
/// A player's team comes from the Sleeper catalog. A team without a game this week (a bye) or a
/// player without a team has no game to start. Anything else (no catalog row, an unrecognised
/// game status, a week the feed lists no games for, a failed read, outside the regular season)
/// is Unknown; cancellation propagates.
/// </summary>
public sealed class SleeperScheduleGameStartedSignal(
    SleeperLeagueReader sleeper,
    IPlayersCatalog catalog,
    ILogger<SleeperScheduleGameStartedSignal> logger
) : IGameStartedSignal
{
    public async Task<IReadOnlyDictionary<string, GameStart>> HasStartedAsync(
        IReadOnlyCollection<string> playerIds,
        CancellationToken ct = default
    )
    {
        var answers = playerIds
            .Distinct(StringComparer.Ordinal)
            .ToDictionary(id => id, _ => GameStart.Unknown, StringComparer.Ordinal);
        try
        {
            if (await ThisWeekAsync(ct) is not { } week)
                return answers;
            var snapshot = await catalog.GetSnapshotAsync(ct);
            foreach (var playerId in answers.Keys)
            {
                if (snapshot.TryGetDetail(playerId, out var player))
                    answers[playerId] = StartOf(player.NflTeam, week);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Sleeper schedule read failed; game starts are unknown.");
        }
        return answers;
    }

    // This regular-season week's games, or null when there is no such week to judge by.
    private async Task<IReadOnlyList<SleeperScheduleGame>?> ThisWeekAsync(CancellationToken ct)
    {
        var state = await sleeper.GetStateAsync(ct);
        if (state is not { season_type: "regular", week: int week, season: { } season })
            return null;
        var games = (await sleeper.GetScheduleAsync(season, ct))
            .Where(g => g.week == week)
            .ToList();
        return games.Count > 0 ? games : null;
    }

    private static GameStart StartOf(string team, IReadOnlyList<SleeperScheduleGame> week)
    {
        // A bye, or the catalog's "FA" for a player without a team: no game to start.
        if (week.FirstOrDefault(g => g.home == team || g.away == team) is not { } game)
            return GameStart.NotStarted;
        return game.status switch
        {
            "pre_game" => GameStart.NotStarted,
            "in_game" or "complete" => GameStart.Started,
            _ => GameStart.Unknown,
        };
    }
}
