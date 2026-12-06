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
    /// As above, but a failed load is also kept, opt-in, for <paramref name="failureTtl"/>: while it
    /// lives each call rethrows it without loading. <paramref name="remember"/> picks which failures
    /// are kept; one that is not stores nothing, as in the overloads above.
    /// </summary>
    public async Task<TValue> GetOrLoadAsync(
        string key,
        Func<Task<TValue>> load,
        Func<TValue, TimeSpan> ttlOf,
        TimeSpan failureTtl,
        Func<Exception, bool> remember
    )
    {
        RethrowRememberedFailure(key);
        try
        {
            return await GetOrLoadAsync(key, load, ttlOf).ConfigureAwait(false);
        }
        catch (Exception ex) when (remember(ex))
        {
            _failures[key] = new Failure(ex, clock.GetUtcNow() + failureTtl);
            throw;
        }
    }

    private void RethrowRememberedFailure(string key)
    {
        if (_failures.TryGetValue(key, out var failure) && clock.GetUtcNow() < failure.Until)
            ExceptionDispatchInfo.Throw(failure.Error);
    }

    private sealed record Failure(Exception Error, DateTimeOffset Until);

    private sealed record Entry(TValue Value, DateTimeOffset Until);
}
