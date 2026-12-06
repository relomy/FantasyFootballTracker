using System.Runtime.ExceptionServices;
using Microsoft.Extensions.Logging;

namespace FantasyFootball.Infrastructure.Providers.Sleeper;

/// <summary>
/// Sleeper reads shared by the provider, the waiver status lookup and the schedule signal, each
/// kept in the process-wide <see cref="SleeperCache"/>. Failures throw (and are not kept, except a
/// schedule failure, briefly), except the rollover, which falls back to the configured id.
/// </summary>
public sealed class SleeperLeagueReader(
    SleeperApiClient api,
    SleeperCache cache,
    ILogger<SleeperLeagueReader> logger
)
{
    private const int MaxRolloverHops = 5;

    /// <summary>
    /// Sleeper issues a new league id every season (the old one stays frozen at last season's
    /// final rosters). A configured id resolves forward to its current-season successor, so the
    /// tracker never reports stale ownership. A failed lookup falls back to the configured id and
    /// is retried next call.
    /// </summary>
    internal async Task<string> ResolveCurrentLeagueIdAsync(string leagueId, CancellationToken ct)
    {
        if (cache.Rollover.TryGet(leagueId, out var hit))
            return hit;

        string resolved;
        try
        {
            resolved = await FollowRolloverAsync(leagueId, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(
                ex,
                "Sleeper rollover lookup failed for league {LeagueId}.",
                leagueId
            );
            return leagueId;
        }

        cache.Rollover.Set(leagueId, resolved, SleeperCache.LeagueFor);
        return resolved;
    }

    private async Task<string> FollowRolloverAsync(string leagueId, CancellationToken ct)
    {
        var resolved = leagueId;
        var state = await GetStateAsync(ct);
        if (!int.TryParse(state?.league_season, out var currentSeason))
            return resolved;
        for (var hop = 0; hop < MaxRolloverHops; hop++)
        {
            var league = await GetLeagueAsync(resolved, ct);
            if (league is null || league.season >= currentSeason)
                break;

            var next = await FindSuccessorAsync(resolved, currentSeason, ct);
            if (next is null)
                break;
            logger.LogInformation(
                "Sleeper league {From} ({Season}) rolled over to {To}.",
                resolved,
                league.season,
                next
            );
            resolved = next;
        }
        return resolved;
    }

    // The successor is the league whose previous_league_id is this one. Sleeper has no "next"
    // pointer, so look through the current-season leagues of this league's members.
    private async Task<string?> FindSuccessorAsync(
        string leagueId,
        int currentSeason,
        CancellationToken ct
    )
    {
        var users = await api.GetUsersAsync(leagueId, ct);
        foreach (var user in users)
        {
            var leagues = await api.GetUserLeaguesAsync(user.user_id, currentSeason, ct);
            var match = leagues.FirstOrDefault(l => l.previous_league_id == leagueId);
            if (match is not null)
                return match.league_id;
        }
        return null;
    }

    /// <summary>The league payload by resolved id; null when Sleeper has no such league.</summary>
    internal Task<SleeperLeague?> GetLeagueAsync(string resolvedLeagueId, CancellationToken ct) =>
        cache.Leagues.GetOrLoadAsync(
            resolvedLeagueId,
            () => api.GetLeagueAsync(resolvedLeagueId, ct),
            SleeperCache.LeagueLifetime
        );

    internal Task<SleeperState?> GetStateAsync(CancellationToken ct) =>
        cache.State.GetOrLoadAsync("nfl", () => api.GetNflStateAsync(ct), SleeperCache.StateFor);

    /// <summary>One round's transactions; null when Sleeper answers 404.</summary>
    internal Task<IReadOnlyList<SleeperTransaction>?> GetTransactionsAsync(
        string resolvedLeagueId,
        int leg,
        CancellationToken ct
    ) =>
        cache.Transactions.GetOrLoadAsync(
            $"{resolvedLeagueId}:{leg}",
            () => api.GetTransactionsAsync(resolvedLeagueId, leg, ct),
            SleeperCache.TransactionsFor
        );

    /// <summary>
    /// The season's regular-season games, kept briefly on a game day. A failed read is remembered
    /// for <see cref="SleeperCache.ScheduleFailureFor"/> and rethrown, so the signal and the lookup
    /// of one request fetch a down feed once between them.
    /// </summary>
    internal async Task<IReadOnlyList<SleeperScheduleGame>> GetScheduleAsync(
        string season,
        CancellationToken ct
    )
    {
        if (cache.ScheduleFailures.TryGet(season, out var failure))
            ExceptionDispatchInfo.Capture(failure).Throw();
        try
        {
            return await cache.Schedules.GetOrLoadAsync(
                season,
                () => api.GetScheduleAsync(season, ct),
                cache.ScheduleLifetime
            );
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            cache.ScheduleFailures.Set(season, ex, SleeperCache.ScheduleFailureFor);
            throw;
        }
    }
}
