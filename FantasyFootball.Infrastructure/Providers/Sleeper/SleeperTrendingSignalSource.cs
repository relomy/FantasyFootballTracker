using FantasyFootball.Application.Trending;

namespace FantasyFootball.Infrastructure.Providers.Sleeper;

public sealed class SleeperTrendingSignalSource(SleeperApiClient api) : ITrendingSignalSource
{
    public Task<IReadOnlyList<TrendingSignalEntry>> GetAsync(
        string activityType,
        int lookbackHours,
        int limit,
        CancellationToken ct = default
    ) => api.GetTrendingAsync(activityType, lookbackHours, limit, ct);
}
