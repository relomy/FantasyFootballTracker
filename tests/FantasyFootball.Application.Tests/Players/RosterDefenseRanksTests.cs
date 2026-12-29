using FantasyFootball.Application.Abstractions;
using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Players;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace FantasyFootball.Application.Tests.Players;

public sealed class RosterDefenseRanksTests
{
    private static readonly MatchupDto Matchup = MatchupDto.Paired(
        13,
        new TeamDto("2", "Them", "Owner"),
        [new PlayerDto("p1", "Player One", "RB", "SF")]
    );

    private static Task<MatchupDto> AttachAsync(
        RanksProvider provider,
        TimeProvider? clock = null,
        ILogger? logger = null,
        CancellationToken ct = default
    ) =>
        RosterDefenseRanks.AttachAsync(
            Matchup,
            provider,
            "L1",
            clock ?? TimeProvider.System,
            logger ?? NullLogger.Instance,
            ct
        );

    private static Checked<OpponentDefense?, DefenseRankReason> ReadFailed { get; } =
        Checked<OpponentDefense?, DefenseRankReason>.Unknown(DefenseRankReason.ReadFailed);

    [Fact]
    public async Task A_read_slower_than_the_limit_leaves_ranks_unknown()
    {
        var never = new TaskCompletionSource<DefenseRanks>();
        var clock = new FiringClock();

        var matchup = await AttachAsync(new(_ => never.Task), clock);

        Assert.Equal(ReadFailed, matchup.Starters[0].OpponentDefense);
        Assert.Equal(RosterDefenseRanks.Limit, clock.Waited);
    }

    [Fact]
    public async Task A_read_that_throws_leaves_ranks_unknown()
    {
        var matchup = await AttachAsync(new(_ => throw new HttpRequestException("down")));

        Assert.Equal(ReadFailed, matchup.Starters[0].OpponentDefense);
    }

    [Fact]
    public async Task A_rethrown_failure_is_warned_about_once()
    {
        var failure = new HttpRequestException("down");
        var provider = new RanksProvider(_ => Task.FromException<DefenseRanks>(failure));
        var logger = new LevelLogger();

        await AttachAsync(provider, logger: logger);
        await AttachAsync(provider, logger: logger);

        Assert.Equal([LogLevel.Warning, LogLevel.Debug], logger.Levels);
    }

    [Fact]
    public async Task A_provider_with_no_ranks_leaves_the_field_null()
    {
        var matchup = await AttachAsync(new(_ => Task.FromResult(DefenseRanks.NotOffered)));

        Assert.Null(matchup.Starters[0].OpponentDefense);
    }

    [Fact]
    public async Task Cancellation_propagates()
    {
        using var cts = new CancellationTokenSource();
        var never = new TaskCompletionSource<DefenseRanks>();

        var attach = AttachAsync(new(_ => never.Task), ct: cts.Token);
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => attach);
    }

    private sealed class LevelLogger : ILogger
    {
        public List<LogLevel> Levels { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter
        ) => Levels.Add(logLevel);
    }

    // Every timer is due at once, so the time limit passes without waiting.
    private sealed class FiringClock : TimeProvider
    {
        public TimeSpan Waited { get; private set; }

        public override ITimer CreateTimer(
            TimerCallback callback,
            object? state,
            TimeSpan dueTime,
            TimeSpan period
        )
        {
            Waited = dueTime;
            return System.CreateTimer(callback, state, TimeSpan.Zero, period);
        }
    }

    private sealed class RanksProvider(Func<CancellationToken, Task<DefenseRanks>> ranks)
        : IFantasyProvider
    {
        public Task<DefenseRanks> GetDefenseRanksAsync(
            string leagueId,
            CancellationToken ct = default
        ) => ranks(ct);

        public Task<PlayoffsDto> GetPlayoffsAsync(
            string leagueId,
            CancellationToken ct = default
        ) => throw new NotSupportedException();

        public Task<LeagueDto?> GetLeagueAsync(string leagueId, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<RosterDto> GetRostersAsync(string leagueId, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlySet<string>?> GetLineupPositionsAsync(
            string leagueId,
            CancellationToken ct = default
        ) => throw new NotSupportedException();

        public Task<IReadOnlyList<WaiverEntryDto>> GetWaiversAsync(
            string leagueId,
            int? week = null,
            CancellationToken ct = default
        ) => throw new NotSupportedException();

        public Task<IReadOnlyList<ActivityEntryDto>> GetActivityAsync(
            string leagueId,
            int weeks = 2,
            CancellationToken ct = default
        ) => throw new NotSupportedException();

        public Task<MatchupDto> GetMatchupAsync(
            string leagueId,
            string teamId,
            CancellationToken ct = default
        ) => throw new NotSupportedException();
    }
}
