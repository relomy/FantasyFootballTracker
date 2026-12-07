using FantasyFootball.Application.Dtos;
using FantasyFootball.Infrastructure.Caching;

namespace FantasyFootball.Infrastructure.Providers.Espn;

/// <summary>
/// The process-wide memory of each ESPN league's Recent activity feed, keyed by league and window
/// and kept <see cref="EntriesFor"/>, so a page that polls does not refetch every scoring period.
/// A failed read is remembered for <see cref="FailureFor"/> and rethrown (see
/// <see cref="TtlCache{TValue}"/>), so a down ESPN is not asked on every poll.
/// </summary>
public sealed class EspnActivityCache(TimeProvider clock)
{
    public static readonly TimeSpan EntriesFor = TimeSpan.FromMinutes(2);
    public static readonly TimeSpan FailureFor = TimeSpan.FromSeconds(10);

    internal TtlCache<IReadOnlyList<ActivityEntryDto>> Feeds { get; } = new(clock);
}
