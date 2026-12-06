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
    /// <summary>
    /// Captures every configured league for <paramref name="players"/>, whose League availability
    /// each league then reports through <see cref="LeagueRosterSnapshotLeague.AvailabilityOf"/>.
    /// </summary>
    Task<LeagueRosterSnapshot> CaptureAsync(
        IReadOnlyCollection<PlayerPosition> players,
        CancellationToken ct = default
    );
}

/// <summary>
/// A player whose League availability is asked for: the id, and the catalog position that
/// No roster slot is judged on (<see cref="Unknown"/> when the catalog has none).
/// </summary>
public sealed record PlayerPosition(string PlayerId, string Position)
{
    /// <summary>The position of a player the catalog does not know; never No roster slot.</summary>
    public const string Unknown = "UNK";
}

/// <summary>
/// A materialized, identity-agnostic view of the configured leagues' rosters.
/// </summary>
public sealed record LeagueRosterSnapshot(IReadOnlyList<LeagueRosterSnapshotLeague> Leagues);

/// <summary>
/// The indexed roster data for one configured league, built once its waiver statuses are known.
/// Its player index, completeness, lineup and waiver statuses stay private: readers ask
/// <see cref="AvailabilityOf"/> for the verdict instead of re-deriving it.
/// </summary>
public sealed class LeagueRosterSnapshotLeague
{
    private static readonly IReadOnlyDictionary<string, WaiverStatus> NoWaiverStatuses =
        new Dictionary<string, WaiverStatus>();

    private readonly LeagueRoster _roster;
    private readonly IReadOnlyDictionary<string, WaiverStatus> _waiverStatuses;

    internal LeagueRosterSnapshotLeague(
        string provider,
        string leagueId,
        string leagueName,
        LeagueRoster roster,
        IReadOnlyDictionary<string, WaiverStatus> waiverStatuses
    )
    {
        Provider = provider;
        LeagueId = leagueId;
        LeagueName = leagueName;
        _roster = roster;
        _waiverStatuses = waiverStatuses;
    }

    public string Provider { get; }
    public string LeagueId { get; }
    public string LeagueName { get; }
    public IReadOnlyList<TeamWithPlayersDto> Teams => _roster.Teams;

    /// <summary>A league whose roster fetch failed (docs/adr/0004).</summary>
    internal static LeagueRosterSnapshotLeague Unavailable(string provider, string leagueId) =>
        new(provider, leagueId, leagueId, LeagueRoster.Unavailable, NoWaiverStatuses);

    /// <summary>
    /// The player's League availability in this league, the one place that rule lives: the
    /// roster's verdict (<see cref="LeagueRoster.VerdictOf"/>) when it settles one; otherwise the
    /// waiver status lookup's Free agent or On waivers, and Unknown (Waiver status unavailable)
    /// when it gave no answer.
    /// </summary>
    public LeagueAvailability AvailabilityOf(string playerId) =>
        _roster.VerdictOf(playerId) ?? WaiverVerdict(playerId);

    private LeagueAvailability WaiverVerdict(string playerId) =>
        _waiverStatuses.GetValueOrDefault(playerId) switch
        {
            WaiverStatus.FreeAgent => new LeagueAvailability.FreeAgent(),
            WaiverStatus.OnWaivers waivers => new LeagueAvailability.OnWaivers(waivers.ClearsAt),
            _ => new LeagueAvailability.Unknown(
                LeagueAvailability.UnknownReason.WaiverStatusUnavailable
            ),
        };
}

/// <summary>
/// Captures every resolvable configured league once per request, in parallel.
/// </summary>
public sealed class LeagueRosterSnapshots(
    IProviderResolver resolver,
    IOptions<LeaguesOptions> leagues,
    IWaiverStatusLookup waiverStatuses
) : ILeagueRosterSnapshots
{
    private readonly IProviderResolver _resolver = resolver;
    private readonly LeaguesOptions _leagues = leagues.Value;
    private readonly IWaiverStatusLookup _waiverStatuses = waiverStatuses;

    public async Task<LeagueRosterSnapshot> CaptureAsync(
        IReadOnlyCollection<PlayerPosition> players,
        CancellationToken ct = default
    )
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
                captures.Add(CaptureLeagueAsync(provider, providerName, leagueId, players, ct));
        }

        return new LeagueRosterSnapshot(await Task.WhenAll(captures));
    }

    private async Task<LeagueRosterSnapshotLeague> CaptureLeagueAsync(
        IFantasyProvider provider,
        string providerName,
        string leagueId,
        IReadOnlyCollection<PlayerPosition> players,
        CancellationToken ct
    )
    {
        LeagueRoster roster;
        string leagueName;
        try
        {
            var rosterTask = provider.GetRostersAsync(leagueId, ct);
            var leagueTask = ResolveLeagueAsync(provider, leagueId, ct);
            await Task.WhenAll(rosterTask, leagueTask);
            // After the roster and league reads, so providers answer from what those loaded.
            var lineup = await ResolveLineupAsync(provider, leagueId, ct);

            roster = LeagueRoster.Loaded(rosterTask.Result, lineup, players);
            leagueName = leagueTask.Result?.Name ?? leagueId;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Providers throw when a league's rosters could not be loaded (docs/adr/0004). This is
            // the single place that failure becomes "unavailable" for every ownership reader.
            return LeagueRosterSnapshotLeague.Unavailable(providerName, leagueId);
        }

        var statuses = await LookUpWaiverStatusesAsync(providerName, leagueId, roster, ct);
        return new LeagueRosterSnapshotLeague(providerName, leagueId, leagueName, roster, statuses);
    }

    // A failed lookup records no statuses, so its players read Unknown (Waiver status
    // unavailable) and the endpoint still answers (docs/adr/0004 amendment).
    private async Task<IReadOnlyDictionary<string, WaiverStatus>> LookUpWaiverStatusesAsync(
        string providerName,
        string leagueId,
        LeagueRoster roster,
        CancellationToken ct
    )
    {
        var absent = roster.AbsentPlayers();
        if (absent.Count == 0)
            return new Dictionary<string, WaiverStatus>();
        try
        {
            return await _waiverStatuses.GetAsync(providerName, leagueId, absent, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return new Dictionary<string, WaiverStatus>();
        }
    }

    // The league name is optional: a failure keeps the roster usable.
    private static async Task<LeagueDto?> ResolveLeagueAsync(
        IFantasyProvider provider,
        string leagueId,
        CancellationToken ct
    )
    {
        try
        {
            return await provider.GetLeagueAsync(leagueId, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return null;
        }
    }

    // The lineup is optional too: a failure leaves it unknown, which never yields No roster slot.
    private static async Task<IReadOnlySet<string>?> ResolveLineupAsync(
        IFantasyProvider provider,
        string leagueId,
        CancellationToken ct
    )
    {
        try
        {
            return await provider.GetLineupPositionsAsync(leagueId, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return null;
        }
    }
}
