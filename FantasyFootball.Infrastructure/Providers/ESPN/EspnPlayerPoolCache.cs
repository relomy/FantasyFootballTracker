using System.Collections.Concurrent;

namespace FantasyFootball.Infrastructure.Providers.Espn;

/// <summary>
/// The process-wide memory of each ESPN league's free agents and players on waivers, keyed by
/// canonical player id and timed by an injected <see cref="TimeProvider"/> so expiry is testable.
/// A league's read is kept <see cref="PoolFor"/>. A league whose read failed (an expired cookie's
/// 401, an outage) is not asked again for <see cref="FailureFor"/>: its players get no answer
/// meanwhile, so pages stay fast. One read per league runs at a time.
/// </summary>
public sealed class EspnPlayerPoolCache(TimeProvider clock) : IDisposable
{
    public static readonly TimeSpan PoolFor = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan FailureFor = TimeSpan.FromMinutes(1);

    private readonly ConcurrentDictionary<string, Remembered> _pools = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, DateTimeOffset> _failedUntil = new(
        StringComparer.Ordinal
    );
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _reads = new(
        StringComparer.Ordinal
    );

    public bool TryGet(string league, out IReadOnlyDictionary<string, EspnPoolPlayer> pool)
    {
        pool = EmptyPool;
        if (
            !_pools.TryGetValue(league, out var remembered)
            || clock.GetUtcNow() >= remembered.Until
        )
            return false;
        pool = remembered.Pool;
        return true;
    }

    public void Store(string league, IReadOnlyDictionary<string, EspnPoolPlayer> pool) =>
        _pools[league] = new Remembered(pool, clock.GetUtcNow() + PoolFor);

    public bool IsFailing(string league) =>
        _failedUntil.TryGetValue(league, out var until) && clock.GetUtcNow() < until;

    public void MarkFailed(string league) => _failedUntil[league] = clock.GetUtcNow() + FailureFor;

    /// <summary>The gate that lets one read per league run at a time.</summary>
    public SemaphoreSlim ReadGate(string league) =>
        _reads.GetOrAdd(league, _ => new SemaphoreSlim(1, 1));

    public void Dispose()
    {
        foreach (var gate in _reads.Values)
            gate.Dispose();
    }

    public static IReadOnlyDictionary<string, EspnPoolPlayer> EmptyPool { get; } =
        new Dictionary<string, EspnPoolPlayer>();

    private sealed record Remembered(
        IReadOnlyDictionary<string, EspnPoolPlayer> Pool,
        DateTimeOffset Until
    );
}
