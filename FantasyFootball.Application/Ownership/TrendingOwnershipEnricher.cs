using FantasyFootball.Application.Abstractions;
using FantasyFootball.Application.Configuration;
using FantasyFootball.Application.Trending;
using Microsoft.Extensions.Options;

namespace FantasyFootball.Application.Ownership;

public interface ITrendingOwnershipEnricher
{
    /// <summary>
    /// Builds a compact ownership summary for each requested player across all configured leagues.
    /// Each league's roster is fetched once (concurrently) and indexed in memory, so the cost is
    /// O(configured leagues) network calls regardless of how many players are summarized. A failure
    /// for one league/provider degrades only that league; the rest still report.
    /// </summary>
    Task<IReadOnlyDictionary<string, OwnershipSummary>> SummarizeAsync(
        IReadOnlyCollection<string> playerIds,
        CancellationToken ct = default
    );
}

public sealed class TrendingOwnershipEnricher(
    IProviderResolver resolver,
    IOptions<LeaguesOptions> leagues,
    ITrendingClock clock
) : ITrendingOwnershipEnricher
{
    private readonly IProviderResolver _resolver = resolver;
    private readonly LeaguesOptions _leagues = leagues.Value;
    private readonly ITrendingClock _clock = clock;

    public async Task<IReadOnlyDictionary<string, OwnershipSummary>> SummarizeAsync(
        IReadOnlyCollection<string> playerIds,
        CancellationToken ct = default
    )
    {
        var ids = playerIds.Distinct(StringComparer.Ordinal).ToArray();
        if (ids.Length == 0)
            return new Dictionary<string, OwnershipSummary>(StringComparer.Ordinal);

        var configured = _leagues
            .SelectMany(kvp =>
                kvp.Value.Distinct(StringComparer.Ordinal)
                    .Select(id => (Provider: kvp.Key.Trim(), LeagueId: id))
            )
            .ToList();

        // Fetch every configured league's rosters once, in parallel.
        var leagues = await Task.WhenAll(
            configured.Select(c => FetchLeagueAsync(c.Provider, c.LeagueId, ct))
        );

        var now = _clock.Now;
        var map = new Dictionary<string, OwnershipSummary>(ids.Length, StringComparer.Ordinal);

        foreach (var id in ids)
        {
            var owned = 0;
            var checkedLeagues = 0;
            var unavailable = 0;
            var ownedIn = new List<OwnedLeagueRef>();

            foreach (var league in leagues)
            {
                if (league is null)
                {
                    unavailable++; // league fetch failed entirely
                }
                else if (league.Owners.TryGetValue(id, out var teamName))
                {
                    owned++;
                    checkedLeagues++;
                    ownedIn.Add(
                        new OwnedLeagueRef(league.Provider, league.LeagueId, league.LeagueName, teamName)
                    );
                }
                else if (league.DataComplete)
                {
                    checkedLeagues++; // a trustworthy "not owned"
                }
                else
                {
                    // Roster membership is incomplete for this league: the player may be one of the
                    // dropped references, so an absence is not a trustworthy "not owned".
                    unavailable++;
                }
            }

            var asOf = checkedLeagues > 0 ? now : (DateTimeOffset?)null;
            map[id] = OwnershipSummary.From(owned, checkedLeagues, unavailable, ownedIn, asOf);
        }

        return map;
    }

    private async Task<LeagueOwnership?> FetchLeagueAsync(
        string provider,
        string leagueId,
        CancellationToken ct
    )
    {
        try
        {
            var fantasyProvider = _resolver.Resolve(provider);
            var rosterTask = fantasyProvider.GetRostersAsync(leagueId, ct);
            var nameTask = SafeLeagueNameAsync(fantasyProvider, leagueId, ct);
            await Task.WhenAll(rosterTask, nameTask);

            var roster = rosterTask.Result;
            var owners = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var team in roster.Teams)
            {
                foreach (var player in team.Players)
                {
                    owners[player.PlayerId] = team.Team.Name;
                }
            }

            return new LeagueOwnership(
                provider,
                leagueId,
                nameTask.Result ?? leagueId,
                owners,
                DataComplete: roster.UnmappedRemainder == 0
            );
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return null; // isolate this league's failure from the rest
        }
    }

    private static async Task<string?> SafeLeagueNameAsync(
        IFantasyProvider provider,
        string leagueId,
        CancellationToken ct
    )
    {
        try
        {
            var league = await provider.GetLeagueAsync(leagueId, ct);
            return league?.Name;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return null; // a missing display name must not sink otherwise-good ownership data
        }
    }

    private sealed record LeagueOwnership(
        string Provider,
        string LeagueId,
        string LeagueName,
        IReadOnlyDictionary<string, string> Owners,
        bool DataComplete
    );
}
