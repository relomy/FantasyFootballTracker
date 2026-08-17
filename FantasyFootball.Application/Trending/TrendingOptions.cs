namespace FantasyFootball.Application.Trending;

public sealed class TrendingCacheOptions
{
    public TimeSpan Freshness { get; set; } = TimeSpan.FromMinutes(5);
}
