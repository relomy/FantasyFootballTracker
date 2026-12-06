using FantasyFootball.Application.Trending;

namespace FantasyFootball.Application.Tests.Trending;

public sealed class TrendingQueryTests
{
    [Fact]
    public void Normalize_rejects_unsupported_lookback_naming_the_query_parameter()
    {
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() =>
            TrendingQuery.Normalize(new TrendingQuery(LookbackHours: 5))
        );

        Assert.Equal("query", ex.ParamName);
        Assert.Equal(5, ex.ActualValue);
        Assert.Contains("LookbackHours", ex.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(4)]
    [InlineData(24)]
    [InlineData(168)]
    public void Normalize_accepts_each_supported_lookback(int hours)
    {
        var normalized = TrendingQuery.Normalize(new TrendingQuery(hours, Limit: 500));

        Assert.Equal(hours, normalized.LookbackHours);
        Assert.Equal(100, normalized.Limit);
    }
}
