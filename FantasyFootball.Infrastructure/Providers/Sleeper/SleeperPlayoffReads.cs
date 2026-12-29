using System.Text.Json;
using FantasyFootball.Application.Dtos;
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
        var matchups = weeks.Select(w => SleeperMatchups.ReadAsync(api, leagueId, w, ct)).ToArray();
        await Task.WhenAll(new Task[] { games, users, rosters }.Concat(matchups));

        var entries = await Task.WhenAll(matchups);
        var teams = await rosters ?? throw Missing("rosters", leagueId);
        ByRoster(teams, r => r.roster_id, "rosters", leagueId);
        return new SleeperPlayoffReads(
            await games ?? throw Missing("bracket", leagueId),
            await users,
            teams,
            weeks
                .Zip(entries)
                .ToDictionary(
                    x => x.First,
                    x =>
                        (IReadOnlyDictionary<int, SleeperMatchupEntry>)
                            ByRoster(x.Second, e => e.roster_id, "matchups", leagueId)
                )
        );
    }

    public PlayoffBracketDto Bracket(
        SleeperPlayoffSeason season,
        IReadOnlyDictionary<int, string> teamNames
    )
    {
        var tree = SleeperPlayoffTree.Build(Games, season.Rounds);
        return new SleeperPlayoffBracketMapper(
            season,
            tree,
            SleeperPlayoffSeeds.Of(Rosters, tree),
            teamNames,
            Matchups
        ).Bracket();
    }

    /// <summary>A payload that is not the expected JSON is unreadable, like any other.</summary>
    public static async Task<T> ReadableAsync<T>(string leagueId, Func<Task<T>> read)
    {
        try
        {
            return await read();
        }
        catch (JsonException ex)
        {
            throw new ProviderUnavailableException(
                $"Sleeper playoffs for league {leagueId} could not be read.",
                ex
            );
        }
    }

    // Two entries for one roster leave its score or record unknown.
    private static Dictionary<int, T> ByRoster<T>(
        List<T> items,
        Func<T, int> rosterId,
        string what,
        string leagueId
    ) =>
        items.DistinctBy(rosterId).Count() == items.Count
            ? items.ToDictionary(rosterId)
            : throw new ProviderUnavailableException(
                $"Sleeper {what} for league {leagueId} list a roster twice."
            );

    private static ProviderUnavailableException Missing(string what, string leagueId) =>
        new($"Sleeper {what} for league {leagueId} could not be loaded.");
}
