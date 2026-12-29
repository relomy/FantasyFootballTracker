using FantasyFootball.Application.Abstractions;
using FantasyFootball.Application.Configuration;
using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Errors;
using FantasyFootball.Application.Ownership;
using Microsoft.Extensions.Options;

namespace FantasyFootball.Application.Tests.Ownership;

/// <summary>
/// A "sleeper" provider serving fixed rosters, so tests capture a real <see cref="LeagueRosterSnapshots"/>.
/// Leagues in <paramref name="failing"/> throw, as providers do when a roster fetch fails (ADR 0004).
/// Leagues in <paramref name="leagueNames"/> report that name; others report no league.
/// </summary>
internal sealed class FakeRosterProvider(
    Dictionary<string, RosterDto> rosters,
    TimeSpan? delay = null,
    IReadOnlySet<string>? failing = null,
    IReadOnlyDictionary<string, string>? leagueNames = null
) : IFantasyProvider
{
    /// <summary>A one-team roster holding <paramref name="playerId"/>.</summary>
    public static RosterDto Roster(string leagueId, string playerId = "p1") =>
        new(
            leagueId,
            new[]
            {
                new TeamWithPlayersDto(
                    new TeamDto("r1", "Team 1", "Owner"),
                    new[] { new PlayerDto(playerId, playerId, "RB", "SF") }
                ),
            }
        );

    private int _activeRosterCalls;
    private readonly TimeSpan _delay = delay ?? TimeSpan.Zero;

    public int RosterCalls { get; private set; }

    /// <summary>Leagues whose lineup positions are known; any other league's are unknown.</summary>
    public Dictionary<string, IReadOnlySet<string>> Lineups { get; } = new(StringComparer.Ordinal);

    /// <summary>When set, every lineup read throws it.</summary>
    public Exception? LineupFailure { get; init; }
    public int MaximumConcurrentRosterCalls { get; private set; }

    /// <summary>Snapshots over this provider for every league id in <paramref name="leagueIds"/>.</summary>
    public LeagueRosterSnapshots Snapshots(params string[] leagueIds) =>
        Snapshots(new LeaguesOptions { ["sleeper"] = leagueIds.ToList() });

    public LeagueRosterSnapshots Snapshots(
        LeaguesOptions options,
        IWaiverStatusLookup? waiverStatuses = null
    ) =>
        new(
            new Resolver(this),
            Options.Create(options),
            waiverStatuses ?? new FreeAgentWaiverStatusLookup()
        );

    /// <summary>Players to capture, each a running back (a position every lineup here uses).</summary>
    public static IReadOnlyCollection<PlayerPosition> RunningBacks(params string[] playerIds) =>
        playerIds.Select(id => new PlayerPosition(id, "RB")).ToArray();

    public async Task<LeagueDto?> GetLeagueAsync(string leagueId, CancellationToken ct = default)
    {
        if (_delay > TimeSpan.Zero)
            await Task.Delay(_delay, ct);
        return leagueNames?.TryGetValue(leagueId, out var name) == true
            ? new LeagueDto(leagueId, name, 2025, "sleeper", "nfl")
            : null;
    }

    public Task<Application.Players.DefenseRanks> GetDefenseRanksAsync(
        string leagueId,
        CancellationToken ct = default
    ) => throw new NotSupportedException();

    public Task<IReadOnlySet<string>?> GetLineupPositionsAsync(
        string leagueId,
        CancellationToken ct = default
    ) =>
        LineupFailure is null
            ? Task.FromResult(Lineups.GetValueOrDefault(leagueId))
            : Task.FromException<IReadOnlySet<string>?>(LineupFailure);

    public async Task<RosterDto> GetRostersAsync(string leagueId, CancellationToken ct = default)
    {
        RosterCalls++;
        var active = Interlocked.Increment(ref _activeRosterCalls);
        MaximumConcurrentRosterCalls = Math.Max(MaximumConcurrentRosterCalls, active);
        try
        {
            if (_delay > TimeSpan.Zero)
                await Task.Delay(_delay, ct);
            if (failing?.Contains(leagueId) == true)
                throw new ProviderUnavailableException($"sleeper league {leagueId} failed");
            return rosters[leagueId];
        }
        finally
        {
            Interlocked.Decrement(ref _activeRosterCalls);
        }
    }

    public Task<IReadOnlyList<WaiverEntryDto>> GetWaiversAsync(
        string leagueId,
        int? week = null,
        CancellationToken ct = default
    ) => Task.FromResult<IReadOnlyList<WaiverEntryDto>>(Array.Empty<WaiverEntryDto>());

    public Task<IReadOnlyList<ActivityEntryDto>> GetActivityAsync(
        string leagueId,
        int weeks = 2,
        CancellationToken ct = default
    ) => Task.FromResult<IReadOnlyList<ActivityEntryDto>>(Array.Empty<ActivityEntryDto>());

    public Task<PlayoffsDto> GetPlayoffsAsync(string leagueId, CancellationToken ct = default) =>
        Task.FromResult(new PlayoffsDto(null));

    public Task<MatchupDto> GetMatchupAsync(
        string leagueId,
        string teamId,
        CancellationToken ct = default
    ) => Task.FromResult(MatchupDto.None());

    private sealed class Resolver(IFantasyProvider sleeper) : IProviderResolver
    {
        public IFantasyProvider Resolve(string provider) =>
            provider == "sleeper" ? sleeper : throw new ArgumentException("unknown provider");
    }
}
