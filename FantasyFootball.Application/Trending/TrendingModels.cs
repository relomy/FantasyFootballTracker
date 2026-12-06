using FantasyFootball.Application.Ownership;
using FantasyFootball.Application.Players;

namespace FantasyFootball.Application.Trending;

public sealed record TrendingSignalEntry(string PlayerId, int Count);

public interface ITrendingSignalSource
{
    Task<IReadOnlyList<TrendingSignalEntry>> GetAsync(
        string activityType,
        int lookbackHours,
        int limit,
        CancellationToken ct = default
    );
}

public interface ITrendingClock
{
    DateTimeOffset Now { get; }
}

public sealed class SystemTrendingClock : ITrendingClock
{
    public DateTimeOffset Now => DateTimeOffset.UtcNow;
}

public sealed record TrendingQuery(int LookbackHours = 24, int Limit = 25)
{
    public static TrendingQuery Normalize(TrendingQuery query)
    {
        if (query.LookbackHours is not (4 or 24 or 168))
            throw new ArgumentOutOfRangeException(
                nameof(query),
                query.LookbackHours,
                "LookbackHours must be 4, 24 or 168."
            );

        return query with
        {
            Limit = Math.Clamp(query.Limit, 1, 100),
        };
    }
}

// Ownership is null until the trending result is enriched across configured leagues; the enrichment
// is layered on separately so trending caching and ownership freshness stay independent.
public sealed record TrendingPlayerDto(
    PlayerDetail Player,
    int ActivityCount,
    OwnershipSummary? Ownership = null
);

public sealed record TrendingSectionDto(
    string ActivityType,
    int LookbackHours,
    int Limit,
    IReadOnlyList<TrendingPlayerDto> Items,
    DateTimeOffset? FetchedAtUtc,
    bool IsStale,
    bool IsUnavailable,
    bool IsPartial,
    int OmittedCount,
    string? Message
);

public sealed record TrendingPlayersDto(
    TrendingQuery Query,
    TrendingSectionDto Adds,
    TrendingSectionDto Drops
);
