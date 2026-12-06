using System.Collections.Concurrent;

namespace FantasyFootball.Infrastructure.Caching;

/// <summary>
/// A process-wide memo whose entries expire, timed by an injected <see cref="TimeProvider"/> so
/// expiry is testable. A load that throws stores nothing, so the next call tries again.
/// Concurrent misses may each load; the last one stored wins.
/// </summary>
public sealed class TtlCache<TValue>(TimeProvider clock)
{
    private readonly ConcurrentDictionary<string, Entry> _entries = new(StringComparer.Ordinal);

    public TimeProvider Clock => clock;

    public bool TryGet(string key, out TValue value)
    {
        if (_entries.TryGetValue(key, out var entry) && clock.GetUtcNow() < entry.Until)
        {
            value = entry.Value;
            return true;
        }
        value = default!;
        return false;
    }

    public void Set(string key, TValue value, TimeSpan ttl) =>
        _entries[key] = new Entry(value, clock.GetUtcNow() + ttl);

    /// <summary>The live entry for <paramref name="key"/>, else <paramref name="load"/>'s value, kept for <paramref name="ttl"/>.</summary>
    public Task<TValue> GetOrLoadAsync(string key, Func<Task<TValue>> load, TimeSpan ttl) =>
        GetOrLoadAsync(key, load, _ => ttl);

    /// <summary>As above, with a lifetime chosen from the loaded value.</summary>
    public async Task<TValue> GetOrLoadAsync(
        string key,
        Func<Task<TValue>> load,
        Func<TValue, TimeSpan> ttlOf
    )
    {
        if (TryGet(key, out var hit))
            return hit;
        var value = await load().ConfigureAwait(false);
        Set(key, value, ttlOf(value));
        return value;
    }

    private sealed record Entry(TValue Value, DateTimeOffset Until);
}
