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
/// No roster slot is judged on ("UNK" when the catalog has none).
/// </summary>
public sealed record PlayerPosition(string PlayerId, string Position);

/// <summary>
/// A materialized, identity-agnostic view of the configured leagues' rosters.
/// </summary>
public sealed record LeagueRosterSnapshot(IReadOnlyList<LeagueRosterSnapshotLeague> Leagues);

/// <summary>
/// The indexed roster data for one configured league. Its player index, completeness, lineup and
/// waiver statuses stay private: readers ask <see cref="AvailabilityOf"/> for the verdict instead
/// of re-deriving it.
/// </summary>
public sealed class LeagueRosterSnapshotLeague
{
    private static readonly IReadOnlyDictionary<string, WaiverStatus> NoWaiverStatuses =
        new Dictionary<string, WaiverStatus>();

    private readonly Dictionary<string, TeamWithPlayersDto> _owners = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _positions;
    private readonly bool _dataComplete;
    private readonly bool _dataAvailable;
    private readonly IReadOnlySet<string>? _lineup;
    private IReadOnlyDictionary<string, WaiverStatus> _waiverStatuses = NoWaiverStatuses;

    private LeagueRosterSnapshotLeague(
        string provider,
        string leagueId,
        string leagueName,
        IReadOnlyList<TeamWithPlayersDto> teams,
        bool dataComplete,
        bool dataAvailable,
        IReadOnlySet<string>? lineup,
        IEnumerable<PlayerPosition> players
    )
    {
        Provider = provider;
        LeagueId = leagueId;
        LeagueName = leagueName;
        Teams = teams;
        _dataComplete = dataComplete;
        _dataAvailable = dataAvailable;
        _lineup = lineup;
        foreach (var team in teams)
        {
            foreach (var player in team.Players)
                _owners.TryAdd(player.PlayerId, team);
        }
        _positions = IndexPositions(players);
    }

    private static Dictionary<string, string> IndexPositions(IEnumerable<PlayerPosition> players)
    {
        var positions = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var player in players)
            positions.TryAdd(player.PlayerId, player.Position);
        return positions;
    }

    public string Provider { get; }
    public string LeagueId { get; }
    public string LeagueName { get; }
    public IReadOnlyList<TeamWithPlayersDto> Teams { get; }

    /// <summary>A league whose rosters loaded; a non-zero unmapped remainder leaves it incomplete.</summary>
    internal static LeagueRosterSnapshotLeague Loaded(
        LeagueDto? league,
        string provider,
        string leagueId,
        RosterDto roster,
        IReadOnlyCollection<PlayerPosition> players
    ) =>
        new(
            provider,
            leagueId,
            league?.Name ?? leagueId,
            roster.Teams,
            dataComplete: roster.UnmappedRemainder == 0,
            dataAvailable: true,
            league?.LineupPositions,
            players
        );

    /// <summary>A league whose roster fetch failed (docs/adr/0004).</summary>
    internal static LeagueRosterSnapshotLeague Unavailable(string provider, string leagueId) =>
        new(
            provider,
            leagueId,
            leagueId,
            Array.Empty<TeamWithPlayersDto>(),
            dataComplete: false, // unread: AvailabilityOf checks availability first
            dataAvailable: false,
            lineup: null,
            []
        );

    /// <summary>The captured players whose verdict waits on the waiver status lookup.</summary>
    internal IReadOnlyList<string> AwaitingWaiverStatus() =>
        _positions.Keys.Where(id => RosterVerdict(id) is null).ToList();

    /// <summary>Records the lookup's answer; an empty answer leaves them Waiver status unavailable.</summary>
    internal void RecordWaiverStatuses(IReadOnlyDictionary<string, WaiverStatus> statuses) =>
        _waiverStatuses = statuses;

    /// <summary>
    /// The player's League availability in this league, the one place that rule lives: a failed
    /// fetch is Unknown (Unavailable league); a player on a team is Owned, even on an Incomplete
    /// roster or without a slot; a position the lineup does not use is No roster slot; an
    /// incomplete roster is Unknown (Incomplete roster); otherwise the waiver status lookup's
    /// Free agent or On waivers, and Unknown (Waiver status unavailable) when it gave no answer.
    /// </summary>
    public LeagueAvailability AvailabilityOf(string playerId) =>
        RosterVerdict(playerId) ?? WaiverVerdict(playerId);

    private LeagueAvailability? RosterVerdict(string playerId)
    {
        if (!_dataAvailable)
            return new LeagueAvailability.Unknown(
                LeagueAvailability.UnknownReason.UnavailableLeague
            );
        if (_owners.TryGetValue(playerId, out var team))
            return new LeagueAvailability.Owned(team);
        if (LineupPositions.HasNoSlotFor(_lineup, _positions.GetValueOrDefault(playerId, "UNK")))
            return new LeagueAvailability.NoRosterSlot();
        if (!_dataComplete)
            return new LeagueAvailability.Unknown(
                LeagueAvailability.UnknownReason.IncompleteRoster
            );
        return null;
    }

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
        LeagueRosterSnapshotLeague league;
        try
        {
            var rosterTask = provider.GetRostersAsync(leagueId, ct);
            var leagueTask = ResolveLeagueAsync(provider, leagueId, ct);
            await Task.WhenAll(rosterTask, leagueTask);

            league = LeagueRosterSnapshotLeague.Loaded(
                leagueTask.Result,
                providerName,
                leagueId,
                rosterTask.Result,
                players
            );
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Providers throw when a league's rosters could not be loaded (docs/adr/0004). This is
            // the single place that failure becomes "unavailable" for every ownership reader.
            return LeagueRosterSnapshotLeague.Unavailable(providerName, leagueId);
        }

        league.RecordWaiverStatuses(await LookUpWaiverStatusesAsync(league, ct));
        return league;
    }

    // A failed lookup records no statuses, so its players read Unknown (Waiver status
    // unavailable) and the endpoint still answers (docs/adr/0004 amendment).
    private async Task<IReadOnlyDictionary<string, WaiverStatus>> LookUpWaiverStatusesAsync(
        LeagueRosterSnapshotLeague league,
        CancellationToken ct
    )
    {
        var absent = league.AwaitingWaiverStatus();
        if (absent.Count == 0)
            return new Dictionary<string, WaiverStatus>();
        try
        {
            return await _waiverStatuses.GetAsync(league.Provider, league.LeagueId, absent, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return new Dictionary<string, WaiverStatus>();
        }
    }

    // League metadata (name, lineup positions) is optional: a failure keeps the roster usable.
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
}
