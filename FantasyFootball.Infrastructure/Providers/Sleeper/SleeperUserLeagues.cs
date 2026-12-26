using Microsoft.Extensions.Logging.Abstractions;

namespace FantasyFootball.Infrastructure.Providers.Sleeper;

/// <summary>A league a Sleeper user belongs to, as needed to configure it.</summary>
public sealed record SleeperUserLeague(string LeagueId, string Name);

/// <summary>A user's leagues and the season they were listed for.</summary>
public sealed record SleeperUserLeagueList(int Season, IReadOnlyList<SleeperUserLeague> Leagues);

/// <summary>
/// Lists a Sleeper user's leagues for the current season, for looking up the ids to configure.
/// </summary>
public static class SleeperUserLeagues
{
    /// <summary>
    /// The current-season leagues of a username or numeric user id; null when Sleeper has no such
    /// user. <paramref name="http"/> carries Sleeper's base address. Failures throw.
    /// </summary>
    public static async Task<SleeperUserLeagueList?> ListAsync(
        HttpClient http,
        string usernameOrUserId,
        CancellationToken ct = default
    )
    {
        var api = new SleeperApiClient(http, NullLogger<SleeperApiClient>.Instance);

        // The leagues endpoint takes only the numeric user id, so resolve first.
        var userId = await api.GetUserIdAsync(usernameOrUserId, ct);
        if (userId is null)
            return null;

        var state = await api.GetNflStateAsync(ct);
        if (!int.TryParse(state?.league_season, out var season))
            throw new InvalidOperationException("Sleeper's NFL state has no league_season.");

        var leagues =
            await api.GetUserLeaguesAsync(userId, season, ct)
            ?? throw new InvalidOperationException(
                $"Sleeper returned no league list for the {season} season."
            );
        return new SleeperUserLeagueList(
            season,
            [.. leagues.Select(league => new SleeperUserLeague(league.league_id, league.name))]
        );
    }
}
