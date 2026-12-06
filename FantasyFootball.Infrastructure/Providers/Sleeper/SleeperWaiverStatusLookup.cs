using FantasyFootball.Application.Ownership;
using FantasyFootball.Application.Players;
using Microsoft.Extensions.Logging;

namespace FantasyFootball.Infrastructure.Providers.Sleeper;

/// <summary>
/// Sleeper's waiver status, derived (Sleeper reports none per player) from the league's waiver
/// settings, its transactions for the current and previous NFL week, and each player's games
/// around now: their days from the Sleeper schedule (team from the Sleeper catalog), and whether
/// this week's has started (<see cref="SleeperWaiverRules"/>). Asked only about players on no
/// current roster, so current rosters always win over transactions. Settings it cannot decode, or
/// a round Sleeper will not return, give no answer: Unknown (Waiver status unavailable), never Free
/// agent; so does the game lock when the schedule or catalog cannot be read. Outside the regular
/// season there is no game lock: only releases and the daily calendar apply.
/// </summary>
public sealed class SleeperWaiverStatusLookup(
    SleeperLeagueReader sleeper,
    IGameStartedSignal games,
    IPlayersCatalog catalog,
    TimeProvider clock,
    ILogger<SleeperWaiverStatusLookup> logger
) : IProviderWaiverStatusLookup
{
    private static readonly IReadOnlyDictionary<string, WaiverStatus> NoAnswers =
        new Dictionary<string, WaiverStatus>();

    private static readonly IReadOnlyDictionary<string, SleeperPlayerGames> NoGames =
        new Dictionary<string, SleeperPlayerGames>();

    public string Provider => "sleeper";

    public async Task<IReadOnlyDictionary<string, WaiverStatus>> GetAsync(
        string leagueId,
        IReadOnlyCollection<string> playerIds,
        CancellationToken ct = default
    )
    {
        var resolved = await sleeper.ResolveCurrentLeagueIdAsync(leagueId, ct);
        var league = await sleeper.GetLeagueAsync(resolved, ct);
        var state = await sleeper.GetStateAsync(ct);
        if (SleeperWaiverRuns.From(league?.settings) is not { } runs || state is null)
            return NoAnswers;

        var inSeason = state.season_type == "regular";
        var rounds = await Task.WhenAll(
            Legs(state, inSeason).Select(leg => sleeper.GetTransactionsAsync(resolved, leg, ct))
        );
        if (rounds.Any(r => r is null))
            return NoAnswers;
        var releases = SleeperReleases.Of(rounds.SelectMany(r => r ?? []));
        var playerGames = inSeason ? await GamesAsync(state, playerIds, ct) : NoGames;

        var now = clock.GetUtcNow();
        var statuses = new Dictionary<string, WaiverStatus>(StringComparer.Ordinal);
        foreach (var playerId in playerIds)
        {
            var release = releases.GetValueOrDefault(playerId);
            SleeperPlayerGames? game = playerGames.TryGetValue(playerId, out var g) ? g : null;
            if (SleeperWaiverRules.StatusOf(runs, release, inSeason, game, now) is { } status)
                statuses[playerId] = status;
        }
        return statuses;
    }

    // Each player's games this week and last; a player missing has games nobody can tell.
    private async Task<IReadOnlyDictionary<string, SleeperPlayerGames>> GamesAsync(
        SleeperState state,
        IReadOnlyCollection<string> playerIds,
        CancellationToken ct
    )
    {
        var started = await games.HasStartedAsync(playerIds, ct);
        try
        {
            if (
                state is not { week: int week, season: { } season }
                || SleeperTeamGames.From(await sleeper.GetScheduleAsync(season, ct), week)
                    is not { } teamGames
            )
                return NoGames;
            var snapshot = await catalog.GetSnapshotAsync(ct);
            var result = new Dictionary<string, SleeperPlayerGames>(StringComparer.Ordinal);
            foreach (var playerId in playerIds)
            {
                if (snapshot.TryGetDetail(playerId, out var player))
                    result[playerId] = teamGames.Of(
                        player.NflTeam,
                        started.GetValueOrDefault(playerId, GameStart.Unknown)
                    );
            }
            return result;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(
                ex,
                "Sleeper schedule or catalog read failed; game locks are unknown."
            );
            return NoGames;
        }
    }

    // The current and previous round cover any clear_days up to 7. Off-season and preseason moves
    // are all filed under round 1, so it is always read outside the regular season.
    private static IEnumerable<int> Legs(SleeperState state, bool inSeason)
    {
        var leg = SleeperRounds.Current(state);
        int[] legs = inSeason ? [leg, leg - 1] : [leg, leg - 1, 1];
        return legs.Select(l => Math.Max(1, l)).Distinct();
    }
}
