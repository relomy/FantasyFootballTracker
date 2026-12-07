using FantasyFootball.Application.Dtos;
using FantasyFootball.Infrastructure.Caching;

namespace FantasyFootball.Infrastructure.Providers.Espn;

/// <summary>
/// The process-wide memory of each ESPN league's Recent activity feed, keyed by league and window
/// and kept <see cref="EntriesFor"/>, so a page that polls does not refetch every scoring period.
/// A failed read stores nothing (see <see cref="TtlCache{TValue}"/>), so it is tried again.
/// </summary>
public sealed class EspnActivityCache(TimeProvider clock)
{
    public static readonly TimeSpan EntriesFor = TimeSpan.FromMinutes(2);

    internal TtlCache<IReadOnlyList<ActivityEntryDto>> Feeds { get; } = new(clock);
}
