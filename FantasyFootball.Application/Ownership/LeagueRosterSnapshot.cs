using FantasyFootball.Application.Abstractions;
using FantasyFootball.Application.Configuration;
using FantasyFootball.Application.Dtos;
using Microsoft.Extensions.Options;

namespace FantasyFootball.Application.Ownership;

/// <summary>
/// Builds the indexed roster view shared by all ownership readers.
/// </summary>
public interface ILeagueRosterSnapshots
{
    Task<LeagueRosterSnapshot> CaptureAsync(CancellationToken ct = default);
}

/// <summary>
/// A materialized, identity-agnostic view of the configured leagues' rosters.
/// </summary>
public sealed record LeagueRosterSnapshot(IReadOnlyList<LeagueRosterSnapshotLeague> Leagues);

/// <summary>
/// The indexed roster data for one configured league.
/// </summary>
public sealed record LeagueRosterSnapshotLeague(
    string Provider,
    string LeagueId,
    string LeagueName,
    IReadOnlyList<TeamWithPlayersDto> Teams,
    IReadOnlyDictionary<string, TeamWithPlayersDto> Owners,
    bool DataComplete,
    bool DataAvailable = true
);

/// <summary>
/// Captures every resolvable configured league once per request, in parallel.
/// </summary>
public sealed class LeagueRosterSnapshots(
    IProviderResolver resolver,
    IOptions<LeaguesOptions> leagues
) : ILeagueRosterSnapshots
{
    private readonly IProviderResolver _resolver = resolver;
    private readonly LeaguesOptions _leagues = leagues.Value;

    public async Task<LeagueRosterSnapshot> CaptureAsync(CancellationToken ct = default)
    {
        var captures = new List<Task<LeagueRosterSnapshotLeague>>();

        foreach (var kvp in _leagues)
        {
            var providerName = kvp.Key.Trim();
            IFantasyProvider? provider;
            try
            {
                provider = _resolver.Resolve(providerName);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                continue;
            }

            if (provider is null)
                continue;

            foreach (var leagueId in kvp.Value.Distinct(StringComparer.Ordinal))
                captures.Add(CaptureLeagueAsync(provider, providerName, leagueId, ct));
        }

        return new LeagueRosterSnapshot(await Task.WhenAll(captures));
    }

    private static async Task<LeagueRosterSnapshotLeague> CaptureLeagueAsync(
        IFantasyProvider provider,
        string providerName,
        string leagueId,
        CancellationToken ct
    )
    {
        try
        {
            var rosterTask = provider.GetRostersAsync(leagueId, ct);
            var nameTask = ResolveLeagueNameAsync(provider, leagueId, ct);
            await Task.WhenAll(rosterTask, nameTask);

            var roster = rosterTask.Result;
            var owners = new Dictionary<string, TeamWithPlayersDto>(StringComparer.Ordinal);
            foreach (var team in roster.Teams)
            {
                foreach (var player in team.Players)
                    owners.TryAdd(player.PlayerId, team);
            }

            return new LeagueRosterSnapshotLeague(
                providerName,
                leagueId,
                nameTask.Result,
                roster.Teams,
                owners,
                DataComplete: roster.UnmappedRemainder == 0
            );
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Providers are intentionally allowed to degrade to an empty, complete roster. The
            // availability bit keeps the trending projection's existing failure accounting honest.
            return new LeagueRosterSnapshotLeague(
                providerName,
                leagueId,
                leagueId,
                Array.Empty<TeamWithPlayersDto>(),
                new Dictionary<string, TeamWithPlayersDto>(StringComparer.Ordinal),
                DataComplete: true,
                DataAvailable: false
            );
        }
    }

    private static async Task<string> ResolveLeagueNameAsync(
        IFantasyProvider provider,
        string leagueId,
        CancellationToken ct
    )
    {
        try
        {
            var league = await provider.GetLeagueAsync(leagueId, ct);
            return league?.Name ?? leagueId;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return leagueId;
        }
    }
}
