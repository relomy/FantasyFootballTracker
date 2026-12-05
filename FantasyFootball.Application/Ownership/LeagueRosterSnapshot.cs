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
/// The indexed roster data for one configured league. Its player index and completeness stay
/// private: readers ask <see cref="AvailabilityOf"/> for the verdict instead of re-deriving it.
/// </summary>
public sealed class LeagueRosterSnapshotLeague
{
    private readonly Dictionary<string, TeamWithPlayersDto> _owners = new(StringComparer.Ordinal);
    private readonly bool _dataComplete;
    private readonly bool _dataAvailable;

    private LeagueRosterSnapshotLeague(
        string provider,
        string leagueId,
        string leagueName,
        IReadOnlyList<TeamWithPlayersDto> teams,
        bool dataComplete,
        bool dataAvailable
    )
    {
        Provider = provider;
        LeagueId = leagueId;
        LeagueName = leagueName;
        Teams = teams;
        _dataComplete = dataComplete;
        _dataAvailable = dataAvailable;
        foreach (var team in teams)
        {
            foreach (var player in team.Players)
                _owners.TryAdd(player.PlayerId, team);
        }
    }

    public string Provider { get; }
    public string LeagueId { get; }
    public string LeagueName { get; }
    public IReadOnlyList<TeamWithPlayersDto> Teams { get; }

    /// <summary>A league whose rosters loaded; a non-zero unmapped remainder leaves it incomplete.</summary>
    internal static LeagueRosterSnapshotLeague Loaded(
        string provider,
        string leagueId,
        string leagueName,
        RosterDto roster
    ) =>
        new(
            provider,
            leagueId,
            leagueName,
            roster.Teams,
            dataComplete: roster.UnmappedRemainder == 0,
            dataAvailable: true
        );

    /// <summary>A league whose roster fetch failed (docs/adr/0004).</summary>
    internal static LeagueRosterSnapshotLeague Unavailable(string provider, string leagueId) =>
        new(
            provider,
            leagueId,
            leagueId,
            Array.Empty<TeamWithPlayersDto>(),
            dataComplete: false, // unread: AvailabilityOf checks availability first
            dataAvailable: false
        );

    /// <summary>
    /// The player's League availability in this league, the one place that rule lives: a failed
    /// fetch is Unknown (Unavailable league); a player on a team is Owned, even on an Incomplete
    /// roster; otherwise a complete roster is Free and an incomplete one Unknown (Incomplete roster).
    /// </summary>
    public LeagueAvailability AvailabilityOf(string playerId)
    {
        if (!_dataAvailable)
            return new LeagueAvailability.Unknown(
                LeagueAvailability.UnknownReason.UnavailableLeague
            );
        if (_owners.TryGetValue(playerId, out var team))
            return new LeagueAvailability.Owned(team);
        if (_dataComplete)
            return new LeagueAvailability.Free();
        return new LeagueAvailability.Unknown(LeagueAvailability.UnknownReason.IncompleteRoster);
    }
}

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

            return LeagueRosterSnapshotLeague.Loaded(
                providerName,
                leagueId,
                nameTask.Result,
                rosterTask.Result
            );
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Providers throw when a league's rosters could not be loaded (docs/adr/0004). This is
            // the single place that failure becomes "unavailable" for every ownership reader.
            return LeagueRosterSnapshotLeague.Unavailable(providerName, leagueId);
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
