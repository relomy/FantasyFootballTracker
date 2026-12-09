namespace FantasyFootball.Api.Tests;

/// <summary>A clock a test moves by setting <see cref="Now"/>.</summary>
public sealed class SettableClock(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = now;

    public override DateTimeOffset GetUtcNow() => Now;
}
