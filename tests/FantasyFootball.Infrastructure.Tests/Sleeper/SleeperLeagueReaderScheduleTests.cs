namespace FantasyFootball.Infrastructure.Tests.Sleeper;

// How the reader keeps a schedule it could not read (ADR 0004: caller cancellation always
// propagates and is never kept).
public sealed class SleeperLeagueReaderScheduleTests : IDisposable
{
    private const string SchedulePath = "schedule/nfl/regular/2026";

    private readonly SleeperFixture _sleeper = new();

    public void Dispose() => _sleeper.Dispose();

    [Fact]
    public async Task A_schedule_read_that_times_out_is_kept_briefly_like_any_failure()
    {
        _sleeper.TimeOutSchedule();

        var timedOut = await Assert.ThrowsAsync<TimeoutException>(() =>
            _sleeper.Reader.GetScheduleAsync("2026", CancellationToken.None)
        );
        Assert.IsAssignableFrom<OperationCanceledException>(timedOut.InnerException);
        await Assert.ThrowsAsync<TimeoutException>(() =>
            _sleeper.Reader.GetScheduleAsync("2026", CancellationToken.None)
        );

        Assert.Equal(1, _sleeper.Requests(SchedulePath));
    }

    [Fact]
    public async Task A_schedule_read_the_caller_cancelled_is_not_kept()
    {
        using var cts = new CancellationTokenSource();
        _sleeper.Stub.ResponseGate = new TaskCompletionSource().Task;
        var cancelled = _sleeper.Reader.GetScheduleAsync("2026", cts.Token);
        await cts.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => cancelled);
        _sleeper.Stub.ResponseGate = null;
        // The stub counts a request as it arrives, so the cancelled one is the first of the two.
        Assert.Equal(1, _sleeper.Requests(SchedulePath));

        var games = await _sleeper.Reader.GetScheduleAsync("2026", CancellationToken.None);

        Assert.NotEmpty(games);
        Assert.Equal(2, _sleeper.Requests(SchedulePath));
    }
}
