using System.Collections.Concurrent;
using System.Runtime.ExceptionServices;

namespace FantasyFootball.Infrastructure.Caching;

/// <summary>
/// A process-wide memo whose entries expire, timed by an injected <see cref="TimeProvider"/> so
/// expiry is testable. A load that throws stores nothing, so the next call tries again, unless the caller opts in to
/// remembering failures (the overload with a failure lifetime).
/// Concurrent misses may each load; the last one stored wins.
/// </summary>
public sealed class TtlCache<TValue>(TimeProvider clock)
{
    private readonly ConcurrentDictionary<string, Entry> _entries = new(StringComparer.Ordinal);

    private readonly ConcurrentDictionary<string, Failure> _failures = new(StringComparer.Ordinal);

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

    /// <summary>
    /// As above, but a failed load is also kept, opt-in, for <paramref name="failureTtl"/>: on a
    /// miss, while it lives each call rethrows the same exception instance without loading.
    /// <paramref name="remember"/> picks which failures are kept; one that is not stores nothing, as
    /// in the overloads above. A live value always wins over a remembered failure, a successful load
    /// clears it, and an expired one is dropped when read. Failures are kept per key, independent of
    /// every other key, and <see cref="TryGet"/> and <see cref="Set"/> ignore them.
    /// </summary>
    public Task<TValue> GetOrLoadAsync(
        string key,
        Func<Task<TValue>> load,
        Func<TValue, TimeSpan> ttlOf,
        TimeSpan failureTtl,
        Func<Exception, bool> remember
    ) =>
        GetOrLoadAsync(
            key,
            () => LoadRememberingFailureAsync(key, load, failureTtl, remember),
            ttlOf
        );

    private async Task<TValue> LoadRememberingFailureAsync(
        string key,
        Func<Task<TValue>> load,
        TimeSpan failureTtl,
        Func<Exception, bool> remember
    )
    {
        RethrowRememberedFailure(key);
        try
        {
            var value = await load().ConfigureAwait(false);
            _failures.TryRemove(key, out _);
            return value;
        }
        catch (Exception ex) when (remember(ex))
        {
            _failures[key] = new Failure(ex, clock.GetUtcNow() + failureTtl);
            throw;
        }
    }

    private void RethrowRememberedFailure(string key)
    {
        if (!_failures.TryGetValue(key, out var failure))
            return;
        if (clock.GetUtcNow() < failure.Until)
            ExceptionDispatchInfo.Throw(failure.Error);
        _failures.TryRemove(new KeyValuePair<string, Failure>(key, failure));
    }

    private sealed record Failure(Exception Error, DateTimeOffset Until);

    private sealed record Entry(TValue Value, DateTimeOffset Until);
}
