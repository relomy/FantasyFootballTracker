namespace FantasyFootball.Api.Tests;

/// <summary>
/// A clock a test moves by setting <see cref="Now"/>. Waits on it end at once unless
/// <see cref="RealWaits"/> is set, so only a test about the waiting pays for it.
/// </summary>
public sealed class SettableClock(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = now;

    public bool RealWaits { get; set; }

    public override DateTimeOffset GetUtcNow() => Now;

    public override ITimer CreateTimer(
        TimerCallback callback,
        object? state,
        TimeSpan dueTime,
        TimeSpan period
    ) =>
        base.CreateTimer(
            callback,
            state,
            RealWaits || dueTime == Timeout.InfiniteTimeSpan ? dueTime : TimeSpan.Zero,
            period
        );
}
