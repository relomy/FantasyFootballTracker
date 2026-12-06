using FantasyFootball.Application.Ownership;
using FantasyFootball.Application.Players;
using FantasyFootball.Infrastructure.Providers.Espn;
using Microsoft.Extensions.Logging;

namespace FantasyFootball.Infrastructure.Providers.Sleeper;

/// <summary>
/// Guards <paramref name="inner"/> (Sleeper's schedule feed) against its stale <c>pre_game</c>: the
/// feed keeps a game pre_game well after kickoff, which reads as not started. A player the inner
/// signal calls NotStarted becomes Started when ESPN's public pro-team schedule gives their team a
/// final kickoff this week that has passed (#199). Nothing else changes: other answers pass
/// through, and a kickoff still to come, a time to be decided, a team ESPN does not list (a bye
/// included), a week or season type with nothing to judge by, or a failed ESPN read (a timeout
/// included) leaves the inner answer. It never produces NotStarted from Unknown. Cancellation
/// propagates (docs/adr/0004).
/// </summary>
public sealed class SleeperKickoffGuardGameStartedSignal(
    IGameStartedSignal inner,
    SleeperLeagueReader sleeper,
    IPlayersCatalog catalog,
    EspnProTeamScheduleReader kickoffs,
    TimeProvider clock,
    ILogger<SleeperKickoffGuardGameStartedSignal> logger
) : IGameStartedSignal
{
    public async Task<IReadOnlyDictionary<string, GameStart>> HasStartedAsync(
        IReadOnlyCollection<string> playerIds,
        CancellationToken ct = default
    )
    {
        var answers = new Dictionary<string, GameStart>(
            await inner.HasStartedAsync(playerIds, ct).ConfigureAwait(false),
            StringComparer.Ordinal
        );
        var notStarted = answers.Where(a => a.Value == GameStart.NotStarted).Select(a => a.Key);
        var pending = notStarted.ToList();
        if (pending.Count == 0)
            return answers;
        try
        {
            foreach (var playerId in await KickedOffAsync(pending, ct).ConfigureAwait(false))
                answers[playerId] = GameStart.Started;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "ESPN kickoff times unavailable; game starts are left as read.");
        }
        return answers;
    }

    // The players whose team's game this week has a final kickoff that has passed.
    private async Task<List<string>> KickedOffAsync(
        IReadOnlyCollection<string> playerIds,
        CancellationToken ct
    )
    {
        var state = await sleeper.GetStateAsync(ct).ConfigureAwait(false);
        if (
            state is not { season_type: "regular", week: int week, season: { } season }
            || !int.TryParse(season, out var year)
        )
            return [];
        var schedule = await kickoffs.GetAsync(year, ct).ConfigureAwait(false);
        var snapshot = await catalog.GetSnapshotAsync(ct).ConfigureAwait(false);
        var now = clock.GetUtcNow();
        return playerIds
            .Where(id =>
                snapshot.TryGetDetail(id, out var player)
                && schedule.KickoffOf(player.NflTeam, week) is { TimeToBeDecided: false } kickoff
                && now >= kickoff.At
            )
            .ToList();
    }
}
