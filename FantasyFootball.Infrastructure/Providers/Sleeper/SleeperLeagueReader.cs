using FantasyFootball.Infrastructure.Caching;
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
            var match = SuccessorIn(leagues, leagueId);
            if (match is not null)
                return match.league_id;
        }
        return null;
    }

    // A member with no league list counts as no match, so the search moves on to the next one.
    private static SleeperLeague? SuccessorIn(List<SleeperLeague>? leagues, string leagueId) =>
        leagues?.FirstOrDefault(l => l.previous_league_id == leagueId);

    /// <summary>The league payload by resolved id; null when Sleeper has no such league.</summary>
    internal Task<SleeperLeague?> GetLeagueAsync(string resolvedLeagueId, CancellationToken ct) =>
        cache.Leagues.GetOrLoadAsync(
            resolvedLeagueId,
            () => api.GetLeagueAsync(resolvedLeagueId, ct),
            SleeperCache.LeagueLifetime
        );

    internal Task<SleeperState?> GetStateAsync(CancellationToken ct) =>
        cache.State.GetOrLoadAsync("nfl", () => api.GetNflStateAsync(ct), SleeperCache.StateFor);

    /// <summary>
    /// The NFL season the state names, and the current week only in the regular season; null when
    /// the state names no season.
    /// </summary>
    internal async Task<SleeperNflSeason?> GetNflSeasonAsync(CancellationToken ct)
    {
        if (await GetStateAsync(ct).ConfigureAwait(false) is not { season: { } season } state)
            return null;
        int? week = state is { season_type: "regular", week: int current } ? current : null;
        return new SleeperNflSeason(season, week);
    }

    /// <summary>
    /// The regular season's current week; null outside the regular season or when the state names no
    /// week or season, so there is no week to judge by.
    /// </summary>
    internal async Task<SleeperSeasonWeek?> GetRegularSeasonWeekAsync(CancellationToken ct) =>
        await GetNflSeasonAsync(ct).ConfigureAwait(false) is { RegularSeasonWeek: int week } nfl
            ? new SleeperSeasonWeek(nfl.Season, week)
            : null;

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
    /// The season's regular-season games, kept briefly on a game day. A failed read, a timeout
    /// included, is remembered for <see cref="SleeperCache.ScheduleFailureFor"/> and rethrown, so
    /// the signal and the lookup fetch a down feed once between them. A read the caller cancelled
    /// is never remembered.
    /// </summary>
    internal Task<IReadOnlyList<SleeperScheduleGame>> GetScheduleAsync(
        string season,
        CancellationToken ct
    ) =>
        cache.Schedules.GetOrLoadAsync(
            season,
            () =>
                ReadTimeout.AsFailureAsync(
                    () => api.GetScheduleAsync(season, ct),
                    $"the {season} schedule",
                    ct
                ),
            cache.ScheduleLifetime,
            SleeperCache.ScheduleFailureFor,
            ReadTimeout.Remember(ct)
        );
}

/// <summary>A week of a Sleeper season: the season as Sleeper spells it (a year).</summary>
internal readonly record struct SleeperSeasonWeek(string Season, int Week);

/// <summary>The NFL season, and its current week when it is the regular season.</summary>
internal readonly record struct SleeperNflSeason(string Season, int? RegularSeasonWeek);
