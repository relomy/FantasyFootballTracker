using FantasyFootball.Application.Ownership;

namespace FantasyFootball.Infrastructure.Providers.Sleeper;

/// <summary>
/// Sleeper's waiver status, derived (Sleeper reports none per player) from the league's waiver
/// settings, its transactions for the current and previous NFL week, and whether each player's game
/// has started (<see cref="SleeperWaiverRules"/>). Asked only about players on no current roster,
/// so current rosters always win over transactions. Settings it cannot decode, or a round Sleeper
/// will not return, give no answer: Unknown (Waiver status unavailable), never Free agent. Outside
/// the regular season there is no game lock: only releases and the daily calendar apply.
/// </summary>
public sealed class SleeperWaiverStatusLookup(
    SleeperLeagueReader sleeper,
    IGameStartedSignal games,
    TimeProvider clock
) : IProviderWaiverStatusLookup
{
    private static readonly IReadOnlyDictionary<string, WaiverStatus> NoAnswers =
        new Dictionary<string, WaiverStatus>();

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
        var started = inSeason
            ? await games.HasStartedAsync(playerIds, ct)
            : new Dictionary<string, GameStart>();

        var now = clock.GetUtcNow();
        var statuses = new Dictionary<string, WaiverStatus>(StringComparer.Ordinal);
        foreach (var playerId in playerIds)
        {
            var release = releases.GetValueOrDefault(playerId);
            var game = started.GetValueOrDefault(playerId, GameStart.Unknown);
            if (SleeperWaiverRules.StatusOf(runs, release, inSeason, game, now) is { } status)
                statuses[playerId] = status;
        }
        return statuses;
    }

    // The current and previous round cover any clear_days up to 7. Off-season and preseason moves
    // are all filed under round 1, so it is always read outside the regular season.
    private static IEnumerable<int> Legs(SleeperState state, bool inSeason)
    {
        var leg = Math.Max(1, state.leg ?? state.week ?? 1);
        int[] legs = inSeason ? [leg, leg - 1] : [leg, leg - 1, 1];
        return legs.Select(l => Math.Max(1, l)).Distinct();
    }
}
