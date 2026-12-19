using System.Net;
using FantasyFootball.Infrastructure.Providers.FantasyPros;
using FantasyFootball.Infrastructure.Providers.Sleeper;
using FantasyFootball.Infrastructure.WaiverRanks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace FantasyFootball.Infrastructure.Tests;

/// <summary>
/// FantasyPros allows one call a second, so the feed spaces its calls from where the one before
/// really got to, not from a schedule drawn up beforehand. Time here is a fake clock a test moves,
/// so a late send is simulated, not waited for.
/// </summary>
public sealed class FantasyProsFeedSpacingTests
{
    private static readonly TimeSpan CallSpacing = TimeSpan.FromSeconds(1.1);

    // Only keeps a hung test from hanging the run; the test never waits on it otherwise.
    private static readonly TimeSpan Guard = TimeSpan.FromSeconds(30);

    [Fact]
    public async Task A_call_that_is_sent_late_delays_the_next_by_the_full_spacing()
    {
        var clock = new FakeTimeProvider();
        using var handler = new ArrivalHandler(clock, lateCall: 1);
        IExpertPanelFeed feed = new FantasyProsFeed(
            new HandlerFactory(handler),
            Options.Create(new FantasyProsOptions { ApiKey = "invented" }),
            clock,
            NullLogger<FantasyProsFeed>.Instance
        );

        var firstCall = handler.NextArrival;
        var read = feed.ReadWeekAsync(new SleeperSeasonWeek("2026", 13));
        await firstCall.WaitAsync(Guard);

        // The second call's turn comes, but the host is too busy to send it...
        clock.Advance(CallSpacing);
        await handler.LateCallReady.WaitAsync(Guard);
        // ...until the time of the third call's turn on the first schedule has passed.
        clock.Advance(CallSpacing);
        handler.SendLateCall();
        while (!read.IsCompleted)
        {
            clock.Advance(TimeSpan.FromSeconds(0.1));
            await Task.Yield();
        }
        await read.WaitAsync(Guard);

        Assert.Equal(WaiverPositions.All.Length, handler.Arrivals.Count);
        Assert.All(
            handler.Arrivals.Zip(handler.Arrivals.Skip(1), (a, b) => b - a),
            gap => Assert.True(gap >= CallSpacing, $"Only {gap} apart.")
        );
    }

    /// <summary>A client per call, as the real factory hands out, so the feed may dispose each.</summary>
    private sealed class HandlerFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) =>
            new(handler, disposeHandler: false)
            {
                BaseAddress = new Uri("https://api.fantasypros.com/"),
            };
    }

    /// <summary>
    /// Answers every call "not published", noting when on the fake clock it arrived. The call
    /// numbered <paramref name="lateCall"/> is held back until <see cref="SendLateCall"/>.
    /// </summary>
    private sealed class ArrivalHandler(FakeTimeProvider clock, int lateCall) : HttpMessageHandler
    {
        private readonly List<DateTimeOffset> _arrivals = [];
        private readonly TaskCompletionSource _lateCallReady = NewSignal();
        private readonly TaskCompletionSource _lateCallSent = NewSignal();
        private TaskCompletionSource _next = NewSignal();
        private int _calls;

        public IReadOnlyList<DateTimeOffset> Arrivals
        {
            get
            {
                lock (_arrivals)
                    return [.. _arrivals];
            }
        }

        /// <summary>Completes when the next call arrives.</summary>
        public Task NextArrival
        {
            get
            {
                lock (_arrivals)
                    return _next.Task;
            }
        }

        /// <summary>Completes when the late call has been handed over, not yet sent.</summary>
        public Task LateCallReady => _lateCallReady.Task;

        public void SendLateCall() => _lateCallSent.SetResult();

        private static TaskCompletionSource NewSignal() =>
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            if (Interlocked.Increment(ref _calls) - 1 == lateCall)
            {
                _lateCallReady.SetResult();
                await _lateCallSent.Task.ConfigureAwait(false);
            }
            TaskCompletionSource arrived;
            lock (_arrivals)
            {
                _arrivals.Add(clock.GetUtcNow());
                arrived = _next;
                _next = NewSignal();
            }
            arrived.SetResult();
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        }
    }
}
