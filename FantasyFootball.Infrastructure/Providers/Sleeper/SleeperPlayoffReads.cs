using FantasyFootball.Application.Errors;

namespace FantasyFootball.Infrastructure.Providers.Sleeper;

/// <summary>
/// What the bracket is made of, each started playoff week's matchups by roster id. A missing
/// payload throws: it must never read as playoffs not started (docs/adr/0004).
/// </summary>
internal sealed record SleeperPlayoffReads(
    List<SleeperBracketGame> Games,
    List<SleeperUser> Users,
    List<SleeperRoster> Rosters,
    IReadOnlyDictionary<int, IReadOnlyDictionary<int, SleeperMatchupEntry>> Matchups
)
{
    public static async Task<SleeperPlayoffReads> ReadAsync(
        SleeperApiClient api,
        string leagueId,
        SleeperPlayoffSeason season,
        CancellationToken ct
    )
    {
        var games = api.GetWinnersBracketAsync(leagueId, ct);
        var users = api.GetUsersAsync(leagueId, ct);
        var rosters = api.GetRostersAsync(leagueId, ct);
        var weeks = Enumerable
            .Range(season.FirstWeek, season.LastWeekStarted - season.FirstWeek + 1)
            .ToList();
        var matchups = weeks.Select(w => MatchupsAsync(api, leagueId, w, ct)).ToArray();
        await Task.WhenAll(new Task[] { games, users, rosters }.Concat(matchups));

        var entries = await Task.WhenAll(matchups);
        return new SleeperPlayoffReads(
            await games ?? throw Missing("bracket", leagueId),
            await users,
            await rosters ?? throw Missing("rosters", leagueId),
            weeks
                .Zip(entries)
                .ToDictionary(
                    x => x.First,
                    x =>
                        (IReadOnlyDictionary<int, SleeperMatchupEntry>)
                            x.Second.ToDictionary(e => e.roster_id)
                )
        );
    }

    /// <summary>A week's pairings. A missing payload is unreadable, not a week without any.</summary>
    public static async Task<List<SleeperMatchupEntry>> MatchupsAsync(
        SleeperApiClient api,
        string leagueId,
        int week,
        CancellationToken ct
    ) => await api.GetMatchupsAsync(leagueId, week, ct) ?? throw Missing("matchups", leagueId);

    private static ProviderUnavailableException Missing(string what, string leagueId) =>
        new($"Sleeper {what} for league {leagueId} could not be loaded.");
}
