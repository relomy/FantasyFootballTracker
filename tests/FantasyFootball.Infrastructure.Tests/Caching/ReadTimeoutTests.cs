using FantasyFootball.Infrastructure.Caching;

namespace FantasyFootball.Infrastructure.Tests.Caching;

// ADR 0004: HttpClient reports a timeout as a cancellation nobody asked for. A read that times out is
// a failure (TimeoutException); the caller's own cancellation is not, and is never remembered.
public sealed class ReadTimeoutTests
{
    [Fact]
    public async Task A_cancellation_nobody_asked_for_is_a_timeout()
    {
        var timedOut = new TaskCanceledException("Timed out.", new TimeoutException());

        var error = await Assert.ThrowsAsync<TimeoutException>(() =>
            ReadTimeout.AsFailureAsync<int>(
                () => Task.FromException<int>(timedOut),
                "the thing",
                CancellationToken.None
            )
        );

        Assert.Contains("the thing", error.Message);
        Assert.Same(timedOut, error.InnerException);
    }

    [Fact]
    public async Task The_callers_own_cancellation_passes_through_and_is_not_remembered()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            ReadTimeout.AsFailureAsync<int>(
                () => Task.FromException<int>(new OperationCanceledException(cts.Token)),
                "the thing",
                cts.Token
            )
        );

        Assert.False(ReadTimeout.Remember(cts.Token)(new OperationCanceledException()));
        Assert.True(ReadTimeout.Remember(CancellationToken.None)(new TimeoutException()));
    }

    [Fact]
    public async Task A_result_and_other_failures_pass_through()
    {
        Assert.Equal(
            7,
            await ReadTimeout.AsFailureAsync(() => Task.FromResult(7), "x", CancellationToken.None)
        );
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            ReadTimeout.AsFailureAsync<int>(
                () => Task.FromException<int>(new InvalidOperationException()),
                "x",
                CancellationToken.None
            )
        );
    }
}
