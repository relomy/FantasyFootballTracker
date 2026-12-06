using System.Collections.Concurrent;

namespace FantasyFootball.Infrastructure.Providers.Espn;

/// <summary>
/// The process-wide memory of ESPN player pool answers, timed by an injected
/// <see cref="TimeProvider"/> so expiry is testable. Per (season, league, ESPN id):
/// <list type="bullet">
/// <item>an entry whose game has started (both lock flags) is kept <see cref="StartedFor"/>; it
/// never flips back;</item>
/// <item>any other entry is kept <see cref="NotStartedFor"/>, so a kickoff shows within a
/// minute;</item>
/// <item>a player ESPN did not return is kept as "no answer" for <see cref="StartedFor"/>.</item>
/// </list>
/// A league whose read failed (an expired cookie's 401, an outage) is not asked again for
/// <see cref="FailureFor"/>: its uncached players get no answer meanwhile, so pages stay fast.
/// One read per league runs at a time; a batch waiting on it reuses what it stored.
/// </summary>
public sealed class EspnPlayerPoolCache(TimeProvider clock) : IDisposable
{
    public static readonly TimeSpan StartedFor = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan NotStartedFor = TimeSpan.FromMinutes(1);
    public static readonly TimeSpan FailureFor = TimeSpan.FromMinutes(1);

    private readonly ConcurrentDictionary<(string League, long EspnId), Remembered> _players =
        new();
    private readonly ConcurrentDictionary<string, DateTimeOffset> _failedUntil = new(
        StringComparer.Ordinal
    );
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _reads = new(
        StringComparer.Ordinal
    );

    /// <summary>True when the player is remembered; <paramref name="entry"/> null means "no answer".</summary>
    public bool TryGet(string league, long espnId, out EspnPoolPlayer? entry)
    {
        entry = null;
        if (!_players.TryGetValue((league, espnId), out var remembered))
            return false;
        if (clock.GetUtcNow() >= remembered.Until)
            return false;
        entry = remembered.Entry;
        return true;
    }

    /// <summary>Remembers an entry, or null for a player ESPN did not return.</summary>
    public void Store(string league, long espnId, EspnPoolPlayer? entry)
    {
        var keepFor =
            entry is null || entry is { LineupLocked: true, RosterLocked: true }
                ? StartedFor
                : NotStartedFor;
        _players[(league, espnId)] = new Remembered(entry, clock.GetUtcNow() + keepFor);
    }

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

    private sealed record Remembered(EspnPoolPlayer? Entry, DateTimeOffset Until);
}
